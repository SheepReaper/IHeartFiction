using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Markdown;
using IHFiction.SharedKernel.Validation;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using MongoDB.Bson;
using MongoDB.Driver;

namespace IHFiction.FictionApi.Features.Authoring;

internal sealed class CreateBookChapter(
    FictionDbContext context,
    IMongoCollection<WorkBody> workBodies,
    AuthorizationService authorizationService,
    TimeProvider dateTimeProvider,
    IOptions<MarkdownOptions> markdownOptions,
    IHostEnvironment environment) : IUseCase, INameEndpoint<CreateBookChapter>
{
    internal static class Errors
    {
        public static readonly DomainError ConcurrencyConflict = CommonErrors.Database.ConcurrencyConflict;
        public static readonly DomainError DatabaseError = CommonErrors.Database.SaveFailed;
        public static readonly DomainError BookNotFound = new("AddChapterToBook.BookNotFound", "The specified book does not exist.");
        public static readonly DomainError TitleExists = new("AddChapterToBook.TitleExists", "A chapter with this title already exists in the book.");
        public static readonly DomainError NotBookOwner = new("AddChapterToBook.NotBookOwner", "Only the owner of the book can add a chapter.");
    }

    /// <summary>
    /// Request body model for adding a new chapter to a book.
    /// </summary>
    /// <param name="Title">The title of the new chapter.</param>
    /// <param name="Content">The content of the chapter in markdown format.</param>
    /// <param name="Note1">Optional note field that can contain additional information about the chapter.</param>
    /// <param name="Note2">Optional second note field for additional author notes or comments.</param>
    internal sealed record CreateBookChapterBody(
        [property: Required(ErrorMessage = "Title is required.")]
        [property: StringLength(200, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 200 characters.")]
        [property: NoHarmfulContent]
        string? Title = null,

        [property: Required(ErrorMessage = "Content is required.")]
        [property: StringLength(1000000, MinimumLength = 1, ErrorMessage = "Content must be between 1 and 1,000,000 characters.")]
        [property: NoHarmfulContent]
        string? Content = null,

        [property: StringLength(5000, ErrorMessage = "Note1 must be 5000 characters or less.")]
        [property: NoHarmfulContent]
        string? Note1 = null,

        [property: StringLength(5000, ErrorMessage = "Note2 must be 5000 characters or less.")]
        [property: NoHarmfulContent]
        string? Note2 = null);

    internal sealed record CreateBookChapterQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<CreateBookChapterResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Response model for adding a new chapter to a book.
    /// </summary>
    /// <param name="BookId">Unique identifier of the book the chapter was added to.</param>
    /// <param name="BookTitle">Title of the book.</param>
    /// <param name="BookUpdatedAt">When the book was last updated.</param>
    /// <param name="ChapterId">Unique identifier for the created chapter.</param>
    /// <param name="ChapterTitle">Title of the created chapter.</param>
    /// <param name="ChapterCreatedAt">When the chapter was created.</param>
    /// <param name="ChapterPublishedAt">When the chapter was published (null if unpublished).</param>
    /// <param name="ChapterUpdatedAt">When the chapter was last updated.</param>
    /// <param name="ContentId">Unique identifier for the chapter content document.</param>
    /// <param name="Content">The content of the chapter in markdown format.</param>
    /// <param name="Note1">Optional note field that can contain additional information about the chapter.</param>
    /// <param name="Note2">Optional second note field for additional author notes or comments.</param>
    /// <param name="ContentUpdatedAt">When the chapter content was last updated.</param>
    internal sealed record CreateBookChapterResponse(
        Ulid BookId,
        string BookTitle,
        DateTime BookUpdatedAt,
        Ulid ChapterId,
        string ChapterTitle,
        DateTime ChapterCreatedAt,
        DateTime? ChapterPublishedAt,
        DateTime ChapterUpdatedAt,
        ObjectId ContentId,
        string Content,
        string? Note1,
        string? Note2,
        DateTime ContentUpdatedAt
    );

    // TODO: this need a strategy to handle the multi context transactions
    // https://learn.microsoft.com/en-us/ef/core/saving/transactions
    public async Task<Result<CreateBookChapterResponse>> HandleAsync(
        Ulid bookId,
        CreateBookChapterBody body,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        Result<Author> authorResult = await authorizationService.GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);

        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        Book? book = await context.Books
            .Include(b => b.Chapters)
            .Include(b => b.Authors)
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);

        if (book is null)
        {

            return Errors.BookNotFound;
        }


        if (!(book.OwnerId == author.Id || book.Authors.Any(a => a.Id == author.Id)))
        {

            return Errors.NotBookOwner;
        }


        MarkdownOptions options = markdownOptions.Value;
        bool isDevelopment = environment.IsDevelopment();

        string sanitizedTitle = InputSanitizationService.SanitizeTitle(body.Title);
        string sanitizedContent = MarkdownSanitizer.SanitizeContent(body.Content, options, isDevelopment);
        string? sanitizedNote1 = MarkdownSanitizer.SanitizeNote(body.Note1, options, isDevelopment);
        string? sanitizedNote2 = MarkdownSanitizer.SanitizeNote(body.Note2, options, isDevelopment);

        if (book.Chapters.Any(c => string.Equals(c.Title, sanitizedTitle, StringComparison.OrdinalIgnoreCase)))
        {

            return Errors.TitleExists;
        }


        try
        {
            ObjectId newWorkBodyId = ObjectId.GenerateNewId();
            WorkBody workBody = new()

            {
                Id = newWorkBodyId,
                Content = sanitizedContent,
                Note1 = sanitizedNote1,
                Note2 = sanitizedNote2,
                UpdatedAt = dateTimeProvider.GetUtcNow().UtcDateTime
            };

            await workBodies.InsertOneAsync(workBody, cancellationToken: cancellationToken);

            Chapter chapter = new()
            {
                Title = sanitizedTitle,
                OwnerId = book.OwnerId,
                Book = book,
                WorkBodyId = workBody.Id,
                // Assign ordering: new chapter should be placed after existing chapters in the book
                Order = book.Chapters.Select(c => c.Order).DefaultIfEmpty(-1).Max() + 1
            };

            foreach (Author existingAuthor in book.Authors)
            {
                chapter.Authors.Add(existingAuthor);
            }


            book.Chapters.Add(chapter);

            await context.SaveChangesAsync(cancellationToken);

            return new CreateBookChapterResponse(
                book.Id,
                book.Title,
                book.UpdatedAt,
                chapter.Id,
                chapter.Title,
                chapter.CreatedAt,
                chapter.PublishedAt,
                chapter.UpdatedAt,
                workBody.Id,
                workBody.Content,
                workBody.Note1,
                workBody.Note2,
                workBody.UpdatedAt
            );
        }
        catch (DbUpdateConcurrencyException)
        {
            return Errors.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            return Errors.DatabaseError;
        }
    }
    public static string EndpointName => nameof(CreateBookChapter);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPost("books/{id:ulid}/chapters", async (
                [FromRoute] Ulid id,
                [AsParameters] CreateBookChapterQuery query,
                [FromBody] CreateBookChapterBody body,
                CreateBookChapter useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<CreateBookChapterResponse> result = await useCase.HandleAsync(id, body, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(created => [
                        linker.Create<GetOwnChapterContent>("self", HttpMethods.Get, [new KeyValuePair<string, string?>("id", created.ChapterId.ToString())])
                    ])
                    .ToCreatedResult($"/chapters/{result.Value?.ChapterId}", query);
            })
            .WithSummary("Add Chapter to Book")
            .WithDescription("Creates a new chapter within a book.")
            .WithTags(ApiTags.Chapters)
            .RequireAuthorization("author")
            .WithStandardResponses()
            .Produces<Linked<CreateBookChapterResponse>>(StatusCodes.Status201Created)
            .Accepts<CreateBookChapterBody>(MediaTypeNames.Application.Json);
        }
    }
}
