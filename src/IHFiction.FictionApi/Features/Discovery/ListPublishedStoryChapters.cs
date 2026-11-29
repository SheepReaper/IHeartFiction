using System.ComponentModel.DataAnnotations;

using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Features.Reading;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;

using Microsoft.AspNetCore.Mvc;

namespace IHFiction.FictionApi.Features.Discovery;

internal sealed class ListPublishedStoryChapters(
    FictionDbContext fictionDb,
    IPaginationService paginator) : IUseCase, INameEndpoint<ListPublishedStoryChapters>
{
    internal static class Errors
    {
        // Use common errors for infrastructure concerns
        public static readonly DomainError DatabaseError = CommonErrors.Database.ConnectionFailed;

        // Business logic errors specific to listing story chapters
        public static readonly DomainError StoryNotFound = new("ListStoryChapters.StoryNotFound", "Story not found.");
        public static readonly DomainError StoryNotPublished = new("ListStoryChapters.StoryNotPublished", "Story is not published.");
        public static readonly DomainError InvalidSortBy = new("ListStoryChapters.InvalidSortBy", "Sort by must be one of: title, createdAt, updatedAt, publishedAt.");
        public static readonly DomainError InvalidSortOrder = new("ListStoryChapters.InvalidSortOrder", "Sort order must be either 'asc' or 'desc'.");
    }

    internal sealed record ListPublishedStoryChaptersQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<ListPublishedStoryChaptersItem>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Represents a single chapter item in the story chapters list.
    /// </summary>
    /// <param name="ChapterId">Unique identifier for the chapter</param>
    /// <param name="Title">Title of the chapter</param>
    /// <param name="Order">Order of the chapter within the story</param>
    /// <param name="PublishedAt">When the chapter was published (null if unpublished)</param>
    /// <param name="CreatedAt">When the chapter was created</param>
    /// <param name="UpdatedAt">When the chapter was last updated</param>
    /// <param name="HasContent">Whether the chapter has content written</param>
    /// <param name="ReadCount">Qualified unique readers</param>
    internal sealed record ListPublishedStoryChaptersItem(
        Ulid ChapterId,
        string Title,
        int Order,
        DateTime? PublishedAt,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        bool HasContent,
        int ReadCount);

    public async Task<Result<PagedCollection<ListPublishedStoryChaptersItem>>> HandleAsync(
        Ulid id,
        CancellationToken cancellationToken = default)
    {
        return await HandleAsync(id, query: null, cancellationToken);
    }


    public async Task<Result<PagedCollection<ListPublishedStoryChaptersItem>>> HandleAsync(
        Ulid id,
        ListPublishedStoryChaptersQuery? query,
        CancellationToken cancellationToken = default)
    {
        Story? story = await fictionDb.Stories.FindAsync([id], cancellationToken);

        if (story is null)
        {

            return Errors.StoryNotFound;
        }

        // Only allow access to published stories

        if (!story.IsPublished)
        {

            return Errors.StoryNotPublished;
        }

        // Build chapter query - only show published chapters for public access

        IOrderedQueryable<Chapter> chaptersQuery = fictionDb.Chapters
            .Where(c => c.StoryId == id)
            .Where(c => c.PublishedAt != null)
            .OrderBy(c => c.Order)
            .ThenBy(c => c.Id);

        IQueryable<ListPublishedStoryChaptersItem> chapterItems = chaptersQuery.Select(c => new ListPublishedStoryChaptersItem(
            c.Id,
            c.Title,
            c.Order,
            c.PublishedAt,
            c.CreatedAt,
            c.UpdatedAt,
            c.WorkBodyId != default,
            c.ReadCount
        ));

        PaginationParams? pagination = string.IsNullOrWhiteSpace(query?.Fields)
            ? null
            : new PaginationParams(Fields: query.Fields);

        return await paginator.ExecutePagedQueryAsync(chapterItems, pagination, cancellationToken);
    }
    public static string EndpointName => nameof(ListPublishedStoryChapters);

    internal static List<LinkItem> BuildChapterItemLinks(LinkService linker, Ulid storyId, ListPublishedStoryChaptersItem chapter)
    {
        string chapterId = chapter.ChapterId.ToString();
        return
        [
            linker.Create<GetPublishedChapterContent>("self", HttpMethods.Get, [new("id", chapterId)]),
            linker.Create<GetPublishedChapterContent>("content", HttpMethods.Get, [new("id", chapterId)]),
            linker.Create<GetPublishedStory>("story", HttpMethods.Get, [new("id", storyId.ToString())])
        ];
    }

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapGet("stories/{id:ulid}/chapters", async (
                [FromRoute] Ulid id,
                [AsParameters] ListPublishedStoryChaptersQuery query,
                ListPublishedStoryChapters useCase,
                LinkService linker,
                CancellationToken cancellationToken) =>
            {
                Result<LinkedPagedCollection<ListPublishedStoryChaptersItem>> result = (await useCase.HandleAsync(id, query, cancellationToken))
                    .WithLinks(
                        linker,
                        Name,
                        chapter => new(chapter, BuildChapterItemLinks(linker, id, chapter)),
                        query,
                        routeValues: [new KeyValuePair<string, string?>("id", id.ToString())],
                        extraCollectionLinks: [linker.Create<GetPublishedStory>("story", HttpMethods.Get, [new KeyValuePair<string, string?>("id", id.ToString())])]);

                return result.ToOkResult(query);
            })
            .WithSummary("List Published Story Chapters")
            .WithDescription("Retrieves a list of published chapters for a specific published story. " +
                "This is a public endpoint that only shows published chapters from published stories. " +
                "Chapters are returned in ascending narrative order, with chapter ID as a deterministic tie-breaker. " +
                "No authentication required.")
            .WithTags(ApiTags.Chapters)
            .AllowAnonymous()
            .WithStandardResponses(unauthorized: false, conflict: false)
            .Produces<LinkedPagedCollection<ListPublishedStoryChaptersItem>>();
        }
    }
}
