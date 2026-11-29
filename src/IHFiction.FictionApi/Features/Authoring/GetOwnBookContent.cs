using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MongoDB.Bson;
using MongoDB.Driver;

namespace IHFiction.FictionApi.Features.Authoring;

internal sealed class GetOwnBookContent(
    IMongoCollection<WorkBody> workBodies,
    FictionDbContext context,
    AuthorizationService authorizationService) : IUseCase, INameEndpoint<GetOwnBookContent>
{
    internal sealed record GetOwnBookContentQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<GetOwnBookContentResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Represents a chapter item within the book content response.
    /// </summary>
    /// <param name="Id">The unique identifier of the chapter.</param>
    /// <param name="Title">The title of the chapter.</param>
    /// <param name="Order">The display order of the chapter.</param>
    /// <param name="ChapterPublishedAt">The date and time when the chapter was published.</param>
    /// <param name="ChapterUpdatedAt">The date and time when the chapter metadata was last updated.</param>
    /// <param name="ContentId">The unique identifier for the content document.</param>
    /// <param name="Content">The chapter content in markdown format.</param>
    /// <param name="Note1">Optional author note about the content.</param>
    /// <param name="Note2">Optional second author note.</param>
    /// <param name="ContentUpdatedAt">The date and time when the content was last updated.</param>
    internal sealed record BookContentChapterItem(
        Ulid Id,
        string Title,
        int Order,
        DateTime? ChapterPublishedAt,
        DateTime ChapterUpdatedAt,
        ObjectId ContentId,
        string Content,
        string? Note1,
        string? Note2,
        DateTime ContentUpdatedAt
    );

    /// <summary>
    /// Response model for retrieving the content of a book owned by the current user.
    /// </summary>
    /// <param name="Id">Unique identifier for the book.</param>
    /// <param name="Title">The title of the book.</param>
    /// <param name="Description">A detailed description of the book.</param>
    /// <param name="Order">The display order of the book within the story.</param>
    /// <param name="StoryId">The unique identifier of the parent story.</param>
    /// <param name="StoryTitle">The title of the parent story.</param>
    /// <param name="Chapters">Collection of chapters within the book.</param>
    /// <param name="PublishedAt">When the book was published (null if unpublished).</param>
    /// <param name="UpdatedAt">When the book was last updated.</param>
    internal sealed record GetOwnBookContentResponse(
        Ulid Id,
        string Title,
        string Description,
        int Order,
        Ulid StoryId,
        string StoryTitle,
        IEnumerable<BookContentChapterItem> Chapters,
        DateTime? PublishedAt,
        DateTime UpdatedAt
    );

    public async Task<Result<GetOwnBookContentResponse>> HandleAsync(
        Ulid id,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default
    )
    {
        Result<AuthorizationService.BookAuthorizationResult> authorizationResult = await authorizationService.AuthorizeBookAccessAsync(
            id,
            claimsPrincipal,
            StoryAccessLevel.Edit,
            cancellationToken: cancellationToken);

        if (authorizationResult.IsFailure)
        {
            // Keep endpoint error semantics stable while allowing resilient book access checks.
            return authorizationResult.DomainError == AuthorizationService.Errors.CollaboratorRequired
                || authorizationResult.DomainError == AuthorizationService.Errors.OwnerOnlyOperation
                || authorizationResult.DomainError == AuthorizationService.Errors.InsufficientPermissions
                ? (Result<GetOwnBookContentResponse>)CommonErrors.Book.NotAuthorized
                : (Result<GetOwnBookContentResponse>)authorizationResult.DomainError;
        }

        Book? book = await context.Books
            .Include(b => b.Story)
            .Include(b => b.Chapters)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (book is null)
        {
            return CommonErrors.Book.NotFound;
        }

        // Materialize chapters and join in-memory to avoid EF Core translation issues

        List<Chapter> chapters = [.. book.Chapters];
        List<ObjectId> workBodyIds = [.. chapters.Select(c => c.WorkBodyId)];
        IEnumerable<WorkBody> cursor = workBodies.Find(wb => workBodyIds.Contains(wb.Id)).ToEnumerable(cancellationToken);

        IEnumerable<BookContentChapterItem> chapterBodies = chapters.Join(cursor, c => c.WorkBodyId, wb => wb.Id, (c, wb) => new BookContentChapterItem(
            c.Id,
            c.Title,
            c.Order,
            c.PublishedAt,
            c.UpdatedAt,
            wb.Id,
            wb.Content,
            wb.Note1,
            wb.Note2,
            wb.UpdatedAt
        ));

        Story story = book.Story;

        return new GetOwnBookContentResponse(
            book.Id,
            book.Title,
            book.Description ?? string.Empty,
            book.Order,
            story.Id,
            story.Title,
            chapterBodies,
            book.PublishedAt,
            book.UpdatedAt
        );
    }
    public static string EndpointName => nameof(GetOwnBookContent);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapGet("me/books/{id:ulid}/content", static async (
                [FromRoute] Ulid id,
                [AsParameters] GetOwnBookContentQuery query,
                GetOwnBookContent useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<GetOwnBookContentResponse> result = await useCase.HandleAsync(id, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(linker, GetOwnBookContent.EndpointName, values: [new KeyValuePair<string, string?>("id", id.ToString())])
                    .ToOkResult(query);
            })
            .WithSummary("Get My Book Content")
            .WithDescription("Retrieves the content of a book owned by the current user, including unpublished works. " +
                "This is a private endpoint for authors to fetch their own content for editing or review. " +
                "Requires authentication and author status.")
            .WithTags(ApiTags.Books)
            .RequireAuthorization("author")
            .WithStandardResponses(conflict: false, validation: false)
            .Produces<Linked<GetOwnBookContentResponse>>();
        }
    }
}
