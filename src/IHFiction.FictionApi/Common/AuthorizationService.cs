using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Common;

/// <summary>
/// Centralized service for handling authentication and authorization logic across endpoints.
/// Eliminates duplicate auth patterns and provides consistent permission checking.
/// </summary>
internal sealed class AuthorizationService(FictionDbContext context, UserService userService)
{
    internal static class Errors
    {
        // Use common errors for infrastructure concerns
        public static readonly DomainError UserNotAuthor = CommonErrors.Author.NotRegistered;
        public static readonly DomainError DatabaseError = CommonErrors.Database.ConnectionFailed;
        public static readonly DomainError StoryNotFound = CommonErrors.Story.NotFound;

        // Authorization-specific errors
        public static readonly DomainError ChapterNotFound = new("Authorization.ChapterNotFound", "Chapter not found.");
        public static readonly DomainError OwnerOnlyOperation = new("Authorization.OwnerOnlyOperation", "Only the owner can perform this operation.");
        public static readonly DomainError CollaboratorRequired = new("Authorization.CollaboratorRequired", "You must be the owner or a collaborator to perform this operation.");
        public static readonly DomainError InsufficientPermissions = CommonErrors.Auth.InsufficientPermissions;
    }
    /// <summary>
    /// Gets the current authenticated author from claims principal.
    /// Standardizes the author retrieval pattern used across multiple endpoints.
    /// </summary>
    public async Task<Result<Author>> GetCurrentAuthorAsync(
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        Result<Author> authorResult = await userService.GetAuthorAsync(claimsPrincipal, cancellationToken);
        return authorResult.IsFailure ? Errors.UserNotAuthor : authorResult.Value;
    }

    /// <summary>
    /// Authorizes story access and returns the story, author, and calculated permissions.
    /// Centralizes the story authorization pattern used in UpdateStoryMetadata, DeleteStory, etc.
    /// </summary>
    public async Task<Result<StoryAuthorizationResult>> AuthorizeStoryAccessAsync(
        Ulid storyId,
        ClaimsPrincipal claimsPrincipal,
        StoryAccessLevel requiredAccess,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        // Get current author
        Result<Author> authorResult = await GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);
        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        IQueryable<Story> query = context.Stories;

        if (includeDeleted)
        {
            query = query.IgnoreQueryFilters();
        }

        // Load story with related data

        query = query
            .Include(s => s.Authors);

        Story? story = await query.FirstOrDefaultAsync(s => s.Id == storyId, cancellationToken);

        if (story is null)
        {

            return Errors.StoryNotFound;
        }

        // Calculate permissions

        StoryPermissions permissions = CalculateStoryPermissions(story, author);

        // Check if user has required access level
        return !permissions.HasAccess(requiredAccess)
          ? (Result<StoryAuthorizationResult>)(requiredAccess switch
          {
              StoryAccessLevel.Delete or StoryAccessLevel.Publish => Errors.OwnerOnlyOperation,
              StoryAccessLevel.Edit => Errors.CollaboratorRequired,
              StoryAccessLevel.Read => Errors.InsufficientPermissions,
              _ => Errors.InsufficientPermissions
          })
          : (Result<StoryAuthorizationResult>)new StoryAuthorizationResult(story, author, permissions);
    }

    /// <summary>
    /// Authorizes chapter access and returns the chapter, author, and calculated permissions.
    /// Centralizes the chapter authorization pattern used in UpdateChapterContent, etc.
    /// </summary>
    public async Task<Result<ChapterAuthorizationResult>> AuthorizeChapterAccessAsync(
        Ulid chapterId,
        ClaimsPrincipal claimsPrincipal,
        StoryAccessLevel requiredAccess,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        // Get current author
        Result<Author> authorResult = await GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);
        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        IQueryable<Chapter> query = context.Chapters;

        if (includeDeleted)
        {
            query = query.IgnoreQueryFilters();
        }

        // Load chapter with related data

        query = query
            .Include(c => c.Authors);

        Chapter? chapter = await query.FirstOrDefaultAsync(c => c.Id == chapterId, cancellationToken);

        if (chapter is null)
        {

            return Errors.ChapterNotFound;
        }

        // Calculate permissions (chapters inherit story permissions)

        StoryPermissions permissions = CalculateChapterPermissions(chapter, author);

        // Check if user has required access level
        return !permissions.HasAccess(requiredAccess)
          ? (Result<ChapterAuthorizationResult>)(requiredAccess switch
          {
              StoryAccessLevel.Delete => Errors.OwnerOnlyOperation,
              StoryAccessLevel.Edit => Errors.CollaboratorRequired,
              StoryAccessLevel.Read or StoryAccessLevel.Publish => Errors.InsufficientPermissions,
              _ => Errors.InsufficientPermissions
          })
          : (Result<ChapterAuthorizationResult>)new ChapterAuthorizationResult(chapter, author, permissions);
    }

    public async Task<Result<BookAuthorizationResult>> AuthorizeBookAccessAsync(Ulid bookId, ClaimsPrincipal claimsPrincipal, StoryAccessLevel requiredAccess, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        Result<Author> authorResult = await GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);

        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        IQueryable<Book> query = context.Books;

        if (includeDeleted)
        {
            query = context.Books.IgnoreQueryFilters();
        }


        query = query.Include(b => b.Story);

        Book? book = await query.FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);

        if (book is null)
        {
            return Errors.StoryNotFound;
        }


        var storyAccess = await context.Stories
            .Where(s => s.Id == book.StoryId)
            .Select(s => new
            {
                IsOwner = s.OwnerId == author.Id,
                IsCollaborator = s.Authors.Any(a => a.Id == author.Id)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (storyAccess is null)
        {
            return Errors.StoryNotFound;
        }


        bool hasStoryAccess = storyAccess.IsOwner || storyAccess.IsCollaborator;

        StoryPermissions storyPermissions = new(
            IsOwner: storyAccess.IsOwner,
            IsCollaborator: storyAccess.IsCollaborator,
            CanRead: hasStoryAccess,
            CanEdit: hasStoryAccess,
            CanDelete: storyAccess.IsOwner,
            CanPublish: storyAccess.IsOwner);

        return !storyPermissions.HasAccess(requiredAccess)
          ? (requiredAccess switch
          {
              StoryAccessLevel.Delete or StoryAccessLevel.Publish => Errors.OwnerOnlyOperation,
              StoryAccessLevel.Edit => Errors.CollaboratorRequired,
              StoryAccessLevel.Read => Errors.InsufficientPermissions,
              _ => Errors.InsufficientPermissions
          })
          : new BookAuthorizationResult(book, author, storyPermissions);
    }

    /// <summary>
    /// Calculates story permissions for a given author.
    /// </summary>
    private static StoryPermissions CalculateStoryPermissions(Story story, Author author)
    {
        bool isOwner = story.OwnerId == author.Id;
        bool isCollaborator = story.Authors.Any(a => a.Id == author.Id);

        return new StoryPermissions(
          IsOwner: isOwner,
          IsCollaborator: isCollaborator,
          CanRead: isOwner || isCollaborator,
          CanEdit: isOwner || isCollaborator,
          CanDelete: isOwner,
          CanPublish: isOwner
        );
    }

    /// <summary>
    /// Calculates chapter permissions for a given author.
    /// </summary>
    private static StoryPermissions CalculateChapterPermissions(Chapter chapter, Author author)
    {
        bool isOwner = chapter.OwnerId == author.Id;
        bool isCollaborator = chapter.Authors.Any(a => a.Id == author.Id);

        return new StoryPermissions(
          IsOwner: isOwner,
          IsCollaborator: isCollaborator,
          CanRead: isOwner || isCollaborator,
          CanEdit: isOwner || isCollaborator,
          CanDelete: isOwner,
          CanPublish: isOwner
        );
    }

    internal record BookAuthorizationResult(Book Book, Author Author, StoryPermissions Permissions);
}

/// <summary>
/// Defines the level of access required for story operations.
/// </summary>
internal enum StoryAccessLevel
{
    Read,
    Edit,
    Delete,
    Publish
}

/// <summary>
/// Represents the permissions a user has for a story or chapter.
/// </summary>
internal record StoryPermissions(
  bool IsOwner,
  bool IsCollaborator,
  bool CanRead,
  bool CanEdit,
  bool CanDelete,
  bool CanPublish)
{
    public bool HasAccess(StoryAccessLevel level)
    {
        return level switch
        {
            StoryAccessLevel.Read => CanRead,
            StoryAccessLevel.Edit => CanEdit,
            StoryAccessLevel.Delete => CanDelete,
            StoryAccessLevel.Publish => CanPublish,
            _ => false
        };
    }

}

/// <summary>
/// Result of story authorization containing the story, author, and permissions.
/// </summary>
internal record StoryAuthorizationResult(Story Story, Author Author, StoryPermissions Permissions);

/// <summary>
/// Result of chapter authorization containing the chapter, author, and permissions.
/// </summary>
internal record ChapterAuthorizationResult(Chapter Chapter, Author Author, StoryPermissions Permissions);
