using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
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

internal sealed class GetOwnStoryContent(
    IMongoCollection<WorkBody> workBodies,
    EntityLoaderService entityLoader,
    AuthorizationService authorizationService) : IUseCase, INameEndpoint<GetOwnStoryContent>
{
    internal sealed record GetOwnStoryContentQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<GetOwnStoryContentResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    internal static class Errors
    {
        public static readonly DomainError StoryNotFound = CommonErrors.Story.NotFound;
        public static readonly DomainError DatabaseError = CommonErrors.Database.ConnectionFailed;
        public static readonly DomainError Forbidden = CommonErrors.Author.NotAuthorized;
        public static readonly DomainError ContentNotFound = new("GetStoryContent.ContentNotFound", "Story content not found.");
    }

    /// <summary>
    /// Represents a summary of a chapter within a story.
    /// </summary>
    /// <param name="Id">Unique identifier for the chapter.</param>
    /// <param name="Title">Title of the chapter.</param>
    /// <param name="Order">The display order of the chapter within the story.</param>
    /// <param name="PublishedAt">When the chapter was published (null if unpublished).</param>
    internal record ChapterSummaryItem(Ulid Id, string Title, int Order, DateTime? PublishedAt);

    /// <summary>
    /// Represents a summary of a book within a story.
    /// </summary>
    /// <param name="Id">Unique identifier for the book.</param>
    /// <param name="Title">Title of the book.</param>
    /// <param name="Order">The display order of the book within the story.</param>
    /// <param name="Description">Description of the book.</param>
    /// <param name="PublishedAt">When the book was published (null if unpublished).</param>
    internal record BookSummaryItem(Ulid Id, string Title, string Description, int Order, DateTime? PublishedAt);

    /// <summary>
    /// Response model for retrieving the content of a story owned by the current user.
    /// </summary>
    /// <param name="StoryId">Unique identifier for the story.</param>
    /// <param name="StoryTitle">Title of the story.</param>
    /// <param name="StoryDescription">Description of the story.</param>
    /// <param name="CompletionStatus">Whether the story is in progress or complete.</param>
    /// <param name="IsPublished">Whether the story is published.</param>
    /// <param name="ContentId">Unique identifier for the content document.</param>
    /// <param name="Content">The content of the story.</param>
    /// <param name="Note1">Optional note field that can contain additional information about the story.</param>
    /// <param name="Note2">Optional second note field for additional author notes or comments.</param>
    /// <param name="ContentUpdatedAt">When the content was last updated.</param>
    /// <param name="StoryUpdatedAt">When the story was last updated.</param>
    /// <param name="HasCoverImage">Whether the story currently has a cover image.</param>
    /// <param name="Tags">Canonical display values assigned to the story.</param>
    /// <param name="Chapters">List of chapters within the story.</param>
    /// <param name="Books">List of books within the story.</param>
    internal sealed record GetOwnStoryContentResponse(
        Ulid StoryId,
        string StoryTitle,
        string StoryDescription,
        string CompletionStatus,
        bool IsPublished,
        ObjectId ContentId,
        string? Content,
        string? Note1,
        string? Note2,
        DateTime? ContentUpdatedAt,
        DateTime StoryUpdatedAt,
        bool HasCoverImage,
        IReadOnlyCollection<string> Tags,
        ICollection<ChapterSummaryItem> Chapters,
        ICollection<BookSummaryItem> Books
    );

    public async Task<Result<GetOwnStoryContentResponse>> HandleAsync(
        Ulid id,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        Story? story = await entityLoader.LoadStoryForConversionAsync(id, cancellationToken);

        if (story is null)
        {

            return Errors.StoryNotFound;
        }


        Result<Author> authorResult = await authorizationService.GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);

        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author? author = authorResult.Value;

        if (author is null || (!story.Authors.Any(a => a.Id == author.Id) && story.OwnerId != author.Id))
        {

            return Errors.Forbidden;
        }


        string? content = null;
        string? note1 = null;
        string? note2 = null;
        DateTime? contentUpdatedAt = null;
        ObjectId? contentId = null;

        if (story.WorkBodyId is not null)
        {
            WorkBody? body = await workBodies.Find(wb => wb.Id == story.WorkBodyId).FirstOrDefaultAsync(cancellationToken);

            if (body is null)
            {

                return Errors.ContentNotFound;
            }


            content = body.Content;
            note1 = body.Note1;
            note2 = body.Note2;
            contentUpdatedAt = body.UpdatedAt;
            contentId = body.Id;
        }

        List<ChapterSummaryItem> chapterSummaries = [.. story.Chapters.Select(c => new ChapterSummaryItem(c.Id, c.Title, c.Order, c.PublishedAt))];
        List<BookSummaryItem> bookSummaries = [.. story.Books.Select(b => new BookSummaryItem(b.Id, b.Title, b.Description, b.Order, b.PublishedAt))];

        return new GetOwnStoryContentResponse(
            story.Id,
            story.Title,
            story.Description,
            story.CompletionStatus.ToString(),
            story.IsPublished,
            contentId ?? ObjectId.Empty,
            content,
            note1,
            note2,
            contentUpdatedAt,
            story.UpdatedAt,
            story.Cover is not null,
            [.. story.Tags
                .Select(tag => tag.ResolveCanonical())
                .DistinctBy(tag => tag.Id)
                .OrderBy(tag => tag.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(tag => tag.Subcategory, StringComparer.OrdinalIgnoreCase)
                .ThenBy(tag => tag.Value, StringComparer.OrdinalIgnoreCase)
                .Select(tag => tag.ToString())],
            chapterSummaries,
            bookSummaries
        );
    }

    public static string EndpointName => nameof(GetOwnStoryContent);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapGet("me/stories/{id:ulid}/content", static async (
                [FromRoute] Ulid id,
                [AsParameters] GetOwnStoryContentQuery query,
                GetOwnStoryContent useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<GetOwnStoryContentResponse> result = await useCase.HandleAsync(id, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(linker, GetOwnStoryContent.EndpointName, values: [new KeyValuePair<string, string?>("id", id.ToString())])
                    .ToOkResult(query);
            })
            .WithSummary("Get My Story Content")
            .WithDescription("Retrieves the content of a story owned by the current user, including unpublished works. " +
                "This is a private endpoint for authors to fetch their own content for editing or review. " +
                "Requires authentication and author status.")
            .WithTags(ApiTags.Stories)
            .RequireAuthorization("author")
            .WithStandardResponses(conflict: false, validation: false)
            .Produces<Linked<GetOwnStoryContentResponse>>();
        }
    }
}
