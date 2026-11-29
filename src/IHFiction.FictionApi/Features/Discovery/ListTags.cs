using System.ComponentModel.DataAnnotations;

using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;
using IHFiction.SharedKernel.Searching;
using IHFiction.SharedKernel.Sorting;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Features.Discovery;

internal sealed class ListTags(
    FictionDbContext context,
    IPaginationService paginator) : IUseCase, INameEndpoint<ListTags>
{
    internal static class Errors
    {
        // Use common errors for infrastructure concerns
        public static readonly DomainError DatabaseError = CommonErrors.Database.ConnectionFailed;

        // Business logic errors specific to listing tags
        public static readonly DomainError InvalidPageSize = new("ListTags.InvalidPageSize", "Page size must be between 1 and 200.");
        public static readonly DomainError InvalidPage = new("ListTags.InvalidPage", "Page must be greater than 0.");
        public static readonly DomainError InvalidSortBy = new("ListTags.InvalidSortBy", "Sort by must be one of: category, value, usage, createdAt.");
        public static readonly DomainError InvalidSortOrder = new("ListTags.InvalidSortOrder", "Sort order must be either 'asc' or 'desc'.");
    }

    internal sealed record ListTagsQuery(
        [property: Range(1, int.MaxValue, ErrorMessage = "Page must be greater than 0.")]
        int Page = 1,

        [property: Range(1, 200, ErrorMessage = "Page size must be between 1 and 200.")]
        int PageSize = 50,

        [property: FromQuery(Name = ISearchSupport.QueryParameterName)]
        [property: StringLength(100, ErrorMessage = "Search term must be 100 characters or less.")]
        string Search = "",

        [property: StringLength(50, ErrorMessage = "Sort field must be 50 characters or less.")]
        [property: SortsType<ListTagsItem>]
        string Sort = "category",

        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<ListTagsItem>]
        string Fields = "",

        [property: StringLength(50, ErrorMessage = "Category must be 50 characters or less.")]
        string? Category = null,

        [property: StringLength(50, ErrorMessage = "Subcategory must be 50 characters or less.")]
        string? Subcategory = null
    ) : IPaginationSupport, ISearchSupport, ISortingSupport, IDataShapingSupport;

    /// <summary>
    /// Represents a single tag item in the tags list response.
    /// </summary>
    /// <param name="TagId">Unique identifier for the tag</param>
    /// <param name="Category">The category this tag belongs to (e.g., "genre", "theme")</param>
    /// <param name="Subcategory">Optional subcategory for more specific classification</param>
    /// <param name="Value">The actual tag value</param>
    /// <param name="CreatedAt">When the tag was first created</param>
    /// <param name="StoryCount">Number of stories that use this tag</param>
    /// <param name="DisplayFormat">Formatted display string for the tag</param>
    /// <param name="NormalizedKey">Stable normalized key used to filter published stories</param>
    /// <param name="RouteKey">Canonical ASCII-safe token used by public tag landing pages</param>
    internal sealed record ListTagsItem(
        Ulid TagId,
        [property: Sortable] string Category,
        string? Subcategory,
        [property: Sortable] string Value,
        [property: Sortable] DateTime CreatedAt,
        [property: Sortable] int StoryCount,
        string DisplayFormat,
        string NormalizedKey,
        string RouteKey)
    {
        public ListTagsItem(
            Ulid tagId,
            string category,
            string? subcategory,
            string value,
            DateTime createdAt,
            int storyCount,
            string displayFormat,
            string normalizedKey)
            : this(tagId, category, subcategory, value, createdAt, storyCount, displayFormat, normalizedKey, normalizedKey) { }
    }

    public async Task<Result<PagedCollection<ListTagsItem>>> HandleAsync(
        ListTagsQuery query,
        CancellationToken cancellationToken = default)
    {
        List<CanonicalTag> tags = await context.Tags
            .AsNoTracking()
            .OfType<CanonicalTag>()
            .Include(tag => tag.Synonyms)
            .ToListAsync(cancellationToken);

        string categoryFilter = InputSanitizationService.SanitizeTag(query.Category);
        if (!string.IsNullOrWhiteSpace(categoryFilter))
        {
            string normalizedCategoryFilter = TagRouteSpec.NormalizeIdentityComponent(categoryFilter);
            tags = [.. tags.Where(tag => string.Equals(
                TagRouteSpec.NormalizeIdentityComponent(tag.Category),
                normalizedCategoryFilter,
                StringComparison.OrdinalIgnoreCase))];
        }

        string subcategoryFilter = InputSanitizationService.SanitizeTag(query.Subcategory);
        if (!string.IsNullOrWhiteSpace(subcategoryFilter))
        {
            string normalizedSubcategoryFilter = TagRouteSpec.NormalizeIdentityComponent(subcategoryFilter);
            tags = [.. tags.Where(tag =>
                tag.Subcategory is not null &&
                string.Equals(
                    TagRouteSpec.NormalizeIdentityComponent(tag.Subcategory),
                    normalizedSubcategoryFilter,
                    StringComparison.OrdinalIgnoreCase))];
        }

        string searchFilter = InputSanitizationService.SanitizeTag(query.Search);
        if (!string.IsNullOrWhiteSpace(searchFilter))
        {
            (string Category, string? Subcategory, string Value)? parsedSearch = TryParseTagSearch(searchFilter);

            tags = [.. tags
                .Where(tag =>
                    MatchesTagSearch(tag, parsedSearch, searchFilter)
                    || tag.Synonyms.Any(synonym => MatchesTagSearch(synonym, parsedSearch, searchFilter)))];
        }

        Dictionary<Ulid, Ulid> familyMap = tags.SelectMany(tag => tag.Synonyms.Select(synonym => (synonym.Id, CanonicalId: tag.Id))
            .Append((tag.Id, CanonicalId: tag.Id))).ToDictionary(item => item.Id, item => item.CanonicalId);
        Ulid[] tagIds = [.. familyMap.Keys];
        var associations = await context.Stories
            .AsNoTracking()
            .Where(story => story.PublishedAt != null)
            .SelectMany(story => story.Tags
                .Where(tag => tagIds.Contains(tag.Id))
                .Select(tag => new { tag.Id, StoryId = story.Id }))
            .ToListAsync(cancellationToken);
        Dictionary<Ulid, int> publishedStoryCounts = associations.GroupBy(item => familyMap[item.Id])
            .ToDictionary(group => group.Key, group => group.Select(item => item.StoryId).Distinct().Count());

        IQueryable<ListTagsItem> proj = tags
            .Select(t => new ListTagsItem(
                t.Id,
                t.Category,
                t.Subcategory,
                t.Value,
                t.CreatedAt,
                publishedStoryCounts.GetValueOrDefault(t.Id),
                t.ToString(),
                t.NormalizedKey,
                TagRouteSpec.CreateRouteToken(t.Id, t.Category, t.Subcategory, t.Value)))
            .AsQueryable();

        proj = proj.ApplySort(query);

        return await paginator.ExecutePagedQueryAsync(proj, query, cancellationToken);
    }

    private static (string Category, string? Subcategory, string Value)? TryParseTagSearch(string search)
    {
        string[] parts = search.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length is < 2 or > 3 ? null : ParseTagSearchParts(parts);
    }

    private static (string Category, string? Subcategory, string Value) ParseTagSearchParts(string[] parts)
    {
        return parts.Length == 2
            ? (parts[0], null, parts[1])
            : (parts[0], parts[1], parts[2]);
    }

    private static bool MatchesTagSearch(Tag tag, (string Category, string? Subcategory, string Value)? parsedSearch, string rawSearch)
    {
        return parsedSearch is { } parsed
            ? TagCanonicalizationService.Matches(
                parsed.Category,
                parsed.Subcategory,
                parsed.Value,
                tag.Category,
                tag.Subcategory,
                tag.Value)
            : tag.Value.StartsWith(rawSearch, StringComparison.OrdinalIgnoreCase) ||
               tag.Category.StartsWith(rawSearch, StringComparison.OrdinalIgnoreCase) ||
               (tag.Subcategory is not null && tag.Subcategory.StartsWith(rawSearch, StringComparison.OrdinalIgnoreCase));
    }

    public static string EndpointName => nameof(ListTags);


    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapGet("tags", async (
                [AsParameters] ListTagsQuery query,
                ListTags useCase,
                LinkService linker,
                CancellationToken cancellationToken) =>
            {
                Result<LinkedPagedCollection<ListTagsItem>> result = (await useCase.HandleAsync(query, cancellationToken))
                    .WithLinks(
                        linker,
                        Name,
                        tag => new(tag, new List<LinkItem>()),
                        query,
                        routeValues:
                        [
                            new(nameof(ListTagsQuery.Category), string.IsNullOrWhiteSpace(query.Category) ? null : query.Category),
                            new(nameof(ListTagsQuery.Subcategory), string.IsNullOrWhiteSpace(query.Subcategory) ? null : query.Subcategory)
                        ]);

                return result.ToOkResult();
            })
            .WithSummary("List Tags")
            .WithDescription("Retrieves a paginated list of all available tags used across stories. " +
                "Supports filtering by Category and Subcategory query parameters and searching by tag value (q). " +
                "Each result exposes the normalized key accepted by the published-story tag filter. " +
                "Tags can be sorted by category, value, usage count, or creation date. " +
                "This is a public endpoint that does not require authentication.")
            .WithTags(ApiTags.Tags)
            .AllowAnonymous() // Public endpoint - no authentication required
            .WithStandardResponses(conflict: false, notFound: false, unauthorized: false, forbidden: false)
            .Produces<LinkedPagedCollection<ListTagsItem>>();
        }
    }
}
