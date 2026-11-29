using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Features.Discovery;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IHFiction.UnitTests.Features.Discovery;

/// <summary>
/// Unit tests for ListStoryChapters functionality
/// Tests request validation, response model construction, and authorization logic
/// </summary>
public class ListStoryChaptersTests
{
    [Fact]
    public void CollectionResponse_WithMultipleChapters_CanBeCreated()
    {
        // Arrange
        List<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> chapters =

        [
            new(Ulid.NewUlid(), "Chapter 1", 0, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, true, 1000),
            new(Ulid.NewUlid(), "Chapter 2", 1, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, false, 0) // Published chapters only
        ];

        // Act
        CollectionResponse<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> response = new(chapters.AsQueryable());

        // Assert
        Assert.Equal(2, response.Data.Count());
        Assert.Equal("Chapter 1", response.Data.First().Title);
        Assert.Equal("Chapter 2", response.Data.Last().Title);
    }

    [Fact]
    public void CollectionResponse_WithSingleChapter_CanBeCreated()
    {
        // Arrange
        List<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> chapters =

        [
            new(Ulid.NewUlid(), "Chapter 1", 0, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, true, 1000)
        ];

        // Act
        CollectionResponse<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> response = new(chapters.AsQueryable());

        // Assert
        Assert.Single(response.Data);
        Assert.Equal("Chapter 1", response.Data.First().Title);
    }

    [Fact]
    public void WithLinks_ForStoryChapters_IncludesStoryIdRouteValue()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        ListPublishedStoryChapters.ListPublishedStoryChaptersItem chapter = new(
            Ulid.NewUlid(), "Chapter 1", 0, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, true, 1000);
        PagedCollection<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> paged = new(
            new[] { chapter }.AsQueryable(),
            1,
            1,
            10);
        LinkService linker = CreateLinkService();

        // Act
        LinkedPagedCollection<ListPublishedStoryChapters.ListPublishedStoryChaptersItem> linked = paged.WithLinks(
            linker,
            ListPublishedStoryChapters.EndpointName,
            static item => new Linked<ListPublishedStoryChapters.ListPublishedStoryChaptersItem>(item, Enumerable.Empty<LinkItem>()),
            new ListPublishedStoryChapters.ListPublishedStoryChaptersQuery(),
            routeValues: [new KeyValuePair<string, string?>("id", storyId.ToString())]);

        // Assert
        LinkItem selfLink = Assert.Single(linked.Links);
        Assert.Equal("self", selfLink.Rel);
        Assert.Equal($"https://example.test/stories/{storyId}/chapters?page=1&pageSize=10", selfLink.Href);
    }

    private static LinkService CreateLinkService()
    {
        StoryChaptersLinkGenerator linkGenerator = new();
        HttpContextAccessor httpContextAccessor = new() { HttpContext = new DefaultHttpContext() };

        return new LinkService(linkGenerator, httpContextAccessor);
    }

    private sealed class StoryChaptersLinkGenerator : LinkGenerator
    {
        public override string? GetPathByAddress<TAddress>(
            TAddress address,
            RouteValueDictionary values,
            PathString pathBase = default,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return GetPathByAddress(
                        httpContext: null,
                        address,
                        values,
                        ambientValues: null,
                        pathBase,
                        fragment,
                        options);
        }

        public override string? GetPathByAddress<TAddress>(
            HttpContext? httpContext,
            TAddress address,
            RouteValueDictionary values,
            RouteValueDictionary? ambientValues = null,
            PathString? pathBase = null,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return null;
        }

        public override string? GetUriByAddress<TAddress>(
            TAddress address,
            RouteValueDictionary values,
            string scheme,
            HostString host,
            PathString pathBase = default,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return GetUriByAddress(
                        httpContext: null,
                        address,
                        values,
                        ambientValues: null,
                        scheme,
                        host,
                        pathBase,
                        fragment,
                        options);
        }


        public override string? GetUriByAddress<TAddress>(
            HttpContext? httpContext,
            TAddress address,
            RouteValueDictionary values,
            RouteValueDictionary? ambientValues = null,
            string? scheme = null,
            HostString? host = null,
            PathString? pathBase = null,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            if (!values.TryGetValue("id", out object? id) || string.IsNullOrWhiteSpace(id?.ToString()))
            {

                return null;
            }


            object? page = values[nameof(IPaginationSupport.Page)];
            object? pageSize = values[nameof(IPaginationSupport.PageSize)];

            return $"https://example.test/stories/{id}/chapters?page={page}&pageSize={pageSize}";
        }
    }
}
