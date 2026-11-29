using System.Text.Json;

using Cysharp.Serialization.Json;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Features.Discovery;
using IHFiction.FictionApi.Features.Reading;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MongoDB.Bson;

namespace IHFiction.UnitTests.Features.Discovery;

/// <summary>
/// Unit tests for ListPublishedStories functionality
/// Tests request validation, response model construction, and query parameter handling
/// </summary>
public class ListPublishedStoriesTests
{
    // Note: Request validation tests removed as they test low-value implementation details.
    // Validation is handled automatically by .NET 10's AddValidation() system with
    // business logic validation in the endpoint implementation.

    [Fact]
    public void PublishedStoryItem_CanBeCreated()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        DateTime publishedAt = DateTime.UtcNow;
        DateTime updatedAt = DateTime.UtcNow.AddMinutes(1);

        // Act
        ListPublishedStories.ListPublishedStoriesItem item = new(
            storyId,
            "Test Story",
            "A test story description",
            publishedAt,
            updatedAt,
            true,  // HasContent
            false, // HasChapters
            false, // HasBooks
            false, // HasCoverImage
            0,
            Ulid.NewUlid(),
            "Author Name");

        // Assert
        Assert.Equal(storyId, item.StoryId);
        Assert.Equal("Test Story", item.Title);
        Assert.Equal("A test story description", item.Description);
        Assert.Equal(publishedAt, item.PublishedAt);
        Assert.Equal(updatedAt, item.UpdatedAt);
        Assert.Equal("Author Name", item.AuthorName);
        Assert.True(item.HasContent);
        Assert.False(item.HasChapters);
        Assert.False(item.HasBooks);
        Assert.Equal(0, item.ChapterCount);
        Assert.Equal("InProgress", item.CompletionStatus);
    }

    [Theory]
    [InlineData(StoryCompletionStatus.InProgress, "InProgress")]
    [InlineData(StoryCompletionStatus.Complete, "Complete")]
    public void PublishedStoryItem_ExposesCompletionStatus(StoryCompletionStatus status, string expected)
    {
        ListPublishedStories.ListPublishedStoriesItem item = new(
            Ulid.NewUlid(), "Story", "Description", DateTime.UtcNow, DateTime.UtcNow,
            true, false, false, false, 0, Ulid.NewUlid(), "Author", 0, status.ToString());

        Assert.Equal(expected, item.CompletionStatus);
    }

    [Fact]
    public async Task HandleAsync_CompletionFilter_ReturnsOnlyMatchingStories()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        context.AddRange(
            author,
            CreatePublishedStory(author, "Ongoing", StoryCompletionStatus.InProgress),
            CreatePublishedStory(author, "Finished", StoryCompletionStatus.Complete));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(CompletionStatus: "Complete"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ListPublishedStories.ListPublishedStoriesItem item = Assert.Single(result.Value.Data);
        Assert.Equal("Finished", item.Title);
        Assert.Equal("Complete", item.CompletionStatus);
    }

    [Fact]
    public async Task HandleAsync_SearchFilter_ReturnsOnlyMatchingStories()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        context.AddRange(
            author,
            CreatePublishedStory(author, "The Ghost of Razgriz", StoryCompletionStatus.Complete),
            CreatePublishedStory(author, "A Tale of Two Cities", StoryCompletionStatus.Complete));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(Search: "Razgriz"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ListPublishedStories.ListPublishedStoriesItem item = Assert.Single(result.Value.Data);
        Assert.Equal("The Ghost of Razgriz", item.Title);
    }


    [Theory]
    [InlineData("notAField")]
    [InlineData("title sideways")]
    [InlineData(",")]
    public async Task HandleAsync_InvalidSort_ReturnsActionableDomainError(string sort)
    {
        await using FictionDbContext context = CreateContext();
        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(Sort: sort),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("ListPublishedStories.InvalidSort", result.DomainError.Code);
        Assert.Contains("publishedAt, title, updatedAt", result.DomainError.Description, StringComparison.Ordinal);
        Assert.Contains("asc or desc", result.DomainError.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(":::")]
    [InlineData("universe::kancolle")]
    [InlineData("universe:kancolle:extra:segment")]
    [InlineData("genre:")]
    [InlineData(":fantasy")]
    public async Task HandleAsync_MalformedTagKey_ReturnsActionableDomainError(string tagKey)
    {
        await using FictionDbContext context = CreateContext();
        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(TagKey: tagKey),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("ListPublishedStories.InvalidTagKey", result.DomainError.Code);
        Assert.Contains("category:value", result.DomainError.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleAsync_TagFilter_FullyQualifiedTag_ReturnsOnlyMatchingStories()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        CanonicalTag fantasyTag = Tag.CreateCanonical("genre", null, "fantasy");
        CanonicalTag sciFiTag = Tag.CreateCanonical("genre", null, "sci-fi");

        Story fantasyStory = CreatePublishedStory(author, "Fantasy Tale", StoryCompletionStatus.Complete);
        fantasyStory.Tags.Add(fantasyTag);

        Story sciFiStory = CreatePublishedStory(author, "Sci-Fi Tale", StoryCompletionStatus.Complete);
        sciFiStory.Tags.Add(sciFiTag);

        context.AddRange(author, fantasyTag, sciFiTag, fantasyStory, sciFiStory);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(TagKey: "genre:fantasy"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ListPublishedStories.ListPublishedStoriesItem item = Assert.Single(result.Value.Data);
        Assert.Equal("Fantasy Tale", item.Title);
    }

    [Fact]
    public async Task HandleAsync_TagFilter_ValueOnlyTag_ReturnsOnlyMatchingStories()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        CanonicalTag fantasyTag = Tag.CreateCanonical("genre", null, "fantasy");
        CanonicalTag sciFiTag = Tag.CreateCanonical("genre", null, "sci-fi");

        Story fantasyStory = CreatePublishedStory(author, "Fantasy Tale", StoryCompletionStatus.Complete);
        fantasyStory.Tags.Add(fantasyTag);

        Story sciFiStory = CreatePublishedStory(author, "Sci-Fi Tale", StoryCompletionStatus.Complete);
        sciFiStory.Tags.Add(sciFiTag);

        context.AddRange(author, fantasyTag, sciFiTag, fantasyStory, sciFiStory);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(TagKey: "fantasy"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ListPublishedStories.ListPublishedStoriesItem item = Assert.Single(result.Value.Data);
        Assert.Equal("Fantasy Tale", item.Title);
    }

    [Fact]
    public async Task HandleAsync_TagFilter_MultiTagIntersection_ReturnsOnlyStoriesMatchingAllTags()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        CanonicalTag fantasyTag = Tag.CreateCanonical("genre", null, "fantasy");
        CanonicalTag romanceTag = Tag.CreateCanonical("genre", null, "romance");
        CanonicalTag actionTag = Tag.CreateCanonical("genre", null, "action");

        Story fantasyRomanceStory = CreatePublishedStory(author, "Fantasy Romance", StoryCompletionStatus.Complete);
        fantasyRomanceStory.Tags.Add(fantasyTag);
        fantasyRomanceStory.Tags.Add(romanceTag);

        Story fantasyOnlyStory = CreatePublishedStory(author, "Fantasy Only", StoryCompletionStatus.Complete);
        fantasyOnlyStory.Tags.Add(fantasyTag);

        Story romanceActionStory = CreatePublishedStory(author, "Romance Action", StoryCompletionStatus.Complete);
        romanceActionStory.Tags.Add(romanceTag);
        romanceActionStory.Tags.Add(actionTag);

        context.AddRange(author, fantasyTag, romanceTag, actionTag, fantasyRomanceStory, fantasyOnlyStory, romanceActionStory);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(TagKey: "fantasy+romance"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ListPublishedStories.ListPublishedStoriesItem item = Assert.Single(result.Value.Data);
        Assert.Equal("Fantasy Romance", item.Title);
    }

    [Fact]
    public async Task HandleAsync_TagFilter_NonExistentTag_ReturnsEmptyResult()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        CanonicalTag fantasyTag = Tag.CreateCanonical("genre", null, "fantasy");
        Story story = CreatePublishedStory(author, "Fantasy Story", StoryCompletionStatus.Complete);
        story.Tags.Add(fantasyTag);

        context.AddRange(author, fantasyTag, story);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(TagKey: "genre:nonexistent"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Data);
    }

    [Theory]
    [InlineData("notAField")]
    [InlineData("storyId,bogus")]
    [InlineData(",")]
    public async Task HandleAsync_InvalidFields_ReturnsActionableDomainError(string fields)
    {
        await using FictionDbContext context = CreateContext();
        ListPublishedStories useCase = new(
            context,
            new PaginationService(Options.Create(new PaginationOptions())));

        Result<PagedCollection<ListPublishedStories.ListPublishedStoriesItem>> result = await useCase.HandleAsync(
            new ListPublishedStories.ListPublishedStoriesQuery(Fields: fields),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("ListPublishedStories.InvalidFields", result.DomainError.Code);
        Assert.Contains("storyId, title, description", result.DomainError.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PaginatedCollectionResponse_CanBeCreated()
    {
        // Arrange
        List<ListPublishedStories.ListPublishedStoriesItem> stories =

        [
            new(Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow, true, false, false, false, 0, Ulid.NewUlid(), "Author 1"),
            new(Ulid.NewUlid(), "Story 2", "Description 2", DateTime.UtcNow, DateTime.UtcNow, false, true, false, true, 5, Ulid.NewUlid(),"Author 2")
        ];

        // Act
        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            stories.AsQueryable(),
            25,  // TotalCount
            2,   // CurrentPage
            10); // PageSize

        // Assert
        Assert.Equal(2, response.Data.Count());
        Assert.Equal(25, response.TotalCount);
        Assert.Equal(3, response.TotalPages);
        Assert.Equal(2, response.CurrentPage);
        Assert.Equal(10, response.PageSize);
        Assert.True(response.HasNextPage);
        Assert.True(response.HasPreviousPage);
    }

    [Fact]
    public void LinkedPagedCollectionResponse_CanBeCreated()
    {
        // Arrange
        ListPublishedStories.ListPublishedStoriesItem item = new(
            Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow,
            true, false, false, false, 0, Ulid.NewUlid(), "Author 1");

        LinkItem selfLink = new("https://example.com/stories/1", "self", "GET");
        Linked<ListPublishedStories.ListPublishedStoriesItem> linkedItem = new(item, [selfLink]);

        List<LinkItem> collectionLinks =

        [
            new("https://example.com/stories?page=2", "self", "GET"),
            new("https://example.com/stories?page=3", "next-page", "GET"),
            new("https://example.com/stories?page=1", "previous-page", "GET")
        ];

        // Act
        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            new[] { linkedItem }.AsQueryable(),
            25,
            2,
            10,
            collectionLinks);

        // Assert
        Assert.Single(response.Data);
        Assert.Equal(25, response.TotalCount);
        Assert.Equal(2, response.CurrentPage);
        Assert.Equal(10, response.PageSize);
        Assert.Equal(3, response.TotalPages);
        Assert.Equal(3, response.Links.Count());
    }

    [Fact]
    public void LinkedPagedCollectionResponse_Items_HaveLinks()
    {
        // Arrange
        ListPublishedStories.ListPublishedStoriesItem item = new(
            Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow,
            true, false, false, false, 0, Ulid.NewUlid(), "Author 1");

        LinkItem selfLink = new("https://example.com/stories/1", "self", "GET");
        Linked<ListPublishedStories.ListPublishedStoriesItem> linkedItem = new(item, [selfLink]);

        // Act / Assert
        Assert.Single(linkedItem.Links);
        Assert.Equal("self", linkedItem.Links.First().Rel);
        Assert.Equal("GET", linkedItem.Links.First().Method);
        Assert.Equal("https://example.com/stories/1", linkedItem.Links.First().Href);
    }

    [Fact]
    public void LinkedPagedCollectionResponse_CollectionLinks_ContainSelfLink()
    {
        // Arrange
        List<LinkItem> collectionLinks =

        [
            new("https://example.com/stories?page=2", "self", "GET"),
            new("https://example.com/stories?page=3", "next-page", "GET"),
            new("https://example.com/stories?page=1", "previous-page", "GET")
        ];

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            Array.Empty<Linked<ListPublishedStories.ListPublishedStoriesItem>>().AsQueryable(),
            25, 2, 10, collectionLinks);

        // Act / Assert
        List<LinkItem> selfLinks = [.. response.Links.Where(static l => l.Rel == "self")];
        Assert.Single(selfLinks);
        Assert.Equal("GET", selfLinks[0].Method);
    }

    [Fact]
    public void LinkedPagedCollectionResponse_MultiPage_CollectionLinks_IncludeNextPageLink()
    {
        // Arrange — page 1 of 3 → next-page link should be present
        List<LinkItem> collectionLinks =

        [
            new("https://example.com/stories?page=1", "self", "GET"),
            new("https://example.com/stories?page=2", "next-page", "GET")
        ];

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            Array.Empty<Linked<ListPublishedStories.ListPublishedStoriesItem>>().AsQueryable(),
            25, 1, 10, collectionLinks);

        // Act / Assert
        Assert.True(response.CurrentPage < response.TotalPages);
        Assert.Contains(response.Links, static l => l.Rel == "next-page");
        Assert.DoesNotContain(response.Links, static l => l.Rel == "previous-page");
    }

    [Fact]
    public void LinkedPagedCollectionResponse_NonFirstPage_CollectionLinks_IncludePreviousPageLink()
    {
        // Arrange — last page of 3 → previous-page link should be present
        List<LinkItem> collectionLinks =

        [
            new("https://example.com/stories?page=3", "self", "GET"),
            new("https://example.com/stories?page=2", "previous-page", "GET")
        ];

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            Array.Empty<Linked<ListPublishedStories.ListPublishedStoriesItem>>().AsQueryable(),
            25, 3, 10, collectionLinks);

        // Act / Assert
        Assert.True(response.CurrentPage > 1);
        Assert.Contains(response.Links, static l => l.Rel == "previous-page");
        Assert.DoesNotContain(response.Links, static l => l.Rel == "next-page");
    }

    [Fact]
    public void LinkedPagedCollectionResponse_SinglePage_HasOnlySelfLink()
    {
        // Arrange — all results fit on one page → only self link
        List<LinkItem> collectionLinks =

        [
            new("https://example.com/stories?page=1", "self", "GET")
        ];

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> response = new(
            Array.Empty<Linked<ListPublishedStories.ListPublishedStoriesItem>>().AsQueryable(),
            5, 1, 10, collectionLinks);

        // Act / Assert
        Assert.Equal(1, response.TotalPages);
        Assert.Single(response.Links);
        Assert.Equal("self", response.Links.Single().Rel);
    }

    [Fact]
    public void WithLinks_FirstPage_AddsSelfAndNextOnly()
    {
        // Arrange
        ListPublishedStories.ListPublishedStoriesItem[] stories =
        [
            new ListPublishedStories.ListPublishedStoriesItem(
                Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow,
                true, false, false, false, 0, Ulid.NewUlid(), "Author 1")
        ];

        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> paged = new(
            stories.AsQueryable(),
            25,
            1,
            10);

        LinkService linker = CreateLinkService();
        ListPublishedStories.ListPublishedStoriesQuery query = new(Page: 1, PageSize: 10, Search: "fantasy", Sort: "publishedAt");

        // Act
        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> linked = paged.WithLinks(
            linker,
            ListPublishedStories.EndpointName,
            static item => new(item, Enumerable.Empty<LinkItem>()),
            query);

        // Assert
        Assert.Contains(linked.Links, static l => l.Rel == "self");
        Assert.Contains(linked.Links, static l => l.Rel == "next-page");
        Assert.DoesNotContain(linked.Links, static l => l.Rel == "previous-page");
    }

    [Fact]
    public void WithLinks_MiddlePage_AddsSelfNextAndPrevious()
    {
        // Arrange
        ListPublishedStories.ListPublishedStoriesItem[] stories =
        [
            new ListPublishedStories.ListPublishedStoriesItem(
                Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow,
                true, false, false, false, 0, Ulid.NewUlid(), "Author 1")
        ];

        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> paged = new(
            stories.AsQueryable(),
            25,
            2,
            10);

        LinkService linker = CreateLinkService();
        ListPublishedStories.ListPublishedStoriesQuery query = new(Page: 2, PageSize: 10, Search: "fantasy", Sort: "publishedAt");

        // Act
        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> linked = paged.WithLinks(
            linker,
            ListPublishedStories.EndpointName,
            static item => new(item, Enumerable.Empty<LinkItem>()),
            query);

        // Assert
        Assert.Contains(linked.Links, static l => l.Rel == "self");
        Assert.Contains(linked.Links, static l => l.Rel == "next-page");
        Assert.Contains(linked.Links, static l => l.Rel == "previous-page");
    }

    [Fact]
    public void WithLinks_LastPage_AddsSelfAndPreviousOnly()
    {
        // Arrange
        ListPublishedStories.ListPublishedStoriesItem[] stories =
        [
            new ListPublishedStories.ListPublishedStoriesItem(
                Ulid.NewUlid(), "Story 1", "Description 1", DateTime.UtcNow, DateTime.UtcNow,
                true, false, false, false, 0, Ulid.NewUlid(), "Author 1")
        ];

        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> paged = new(
            stories.AsQueryable(),
            25,
            3,
            10);

        LinkService linker = CreateLinkService();
        ListPublishedStories.ListPublishedStoriesQuery query = new(Page: 3, PageSize: 10, Search: "fantasy", Sort: "publishedAt");

        // Act
        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> linked = paged.WithLinks(
            linker,
            ListPublishedStories.EndpointName,
            static item => new(item, Enumerable.Empty<LinkItem>()),
            query);

        // Assert
        Assert.Contains(linked.Links, static l => l.Rel == "self");
        Assert.DoesNotContain(linked.Links, static l => l.Rel == "next-page");
        Assert.Contains(linked.Links, static l => l.Rel == "previous-page");
    }

    [Fact]
    public void WithLinks_TagFilter_PreservesFilterAcrossCollectionLinks()
    {
        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> paged = new(
            Array.Empty<ListPublishedStories.ListPublishedStoriesItem>().AsQueryable(),
            25,
            1,
            10);
        ListPublishedStories.ListPublishedStoriesQuery query = new(TagKey: "universe:kancolle");

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> linked = paged.WithLinks(
            CreateLinkService(),
            ListPublishedStories.EndpointName,
            static item => new(item, Enumerable.Empty<LinkItem>()),
            query,
            routeValues: [new(nameof(ListPublishedStories.ListPublishedStoriesQuery.TagKey), query.TagKey)]);

        Assert.All(linked.Links, static link => Assert.Contains("TagKey=universe:kancolle", link.Href, StringComparison.Ordinal));
    }

    [Fact]
    public void WithLinks_FieldSelection_PreservesSelectionAcrossCollectionLinks()
    {
        PagedCollection<ListPublishedStories.ListPublishedStoriesItem> paged = new(
            Array.Empty<ListPublishedStories.ListPublishedStoriesItem>().AsQueryable(),
            25,
            1,
            10);
        ListPublishedStories.ListPublishedStoriesQuery query = new(Fields: "storyId,title");

        LinkedPagedCollection<ListPublishedStories.ListPublishedStoriesItem> linked = paged.WithLinks(
            CreateLinkService(),
            ListPublishedStories.EndpointName,
            static item => new(item, Enumerable.Empty<LinkItem>()),
            query,
            routeValues: [new(nameof(ListPublishedStories.ListPublishedStoriesQuery.Fields), query.Fields)]);

        Assert.All(linked.Links, static link => Assert.Contains("Fields=storyId,title", link.Href, StringComparison.Ordinal));
    }

    [Fact]
    public void MapEndpoint_MapsConsolidatedStoriesRoute()
    {
        WebApplication app = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder().Build();
        new ListPublishedStories.Endpoint().MapEndpoint(app);

        List<string?> routes = [.. ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(static ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(static ep => ep.RoutePattern.RawText)];

        Assert.Contains("stories", routes);
        Assert.DoesNotContain("stories/published", routes);
    }

    [Fact]
    public async Task HypermediaLinks_AllowTraversalFromStoriesWithProjectionToAuthorStoryAndChapters()
    {
        string databaseName = Guid.NewGuid().ToString();
        Ulid authorId = Ulid.NewUlid();
        Ulid storyId = Ulid.NewUlid();
        Ulid chapter1Id = Ulid.NewUlid();
        Ulid chapter2Id = Ulid.NewUlid();

        await using (FictionDbContext seedContext = CreateContext(databaseName))
        {
            Author author = new()

            {
                Id = authorId,
                UserId = Guid.NewGuid(),
                Name = "Jane Navigator"
            };
            Story story = new()

            {
                Id = storyId,
                Title = "Navigable Odyssey",
                Description = "A multi-chapter story with navigable links.",
                Owner = author,
                OwnerId = author.Id,
                PublishedAt = DateTime.UtcNow,
                CompletionStatus = StoryCompletionStatus.InProgress
            };
            story.Authors.Add(author);

            Chapter chapter1 = new()

            {
                Id = chapter1Id,
                Title = "Chapter 1: Departure",
                Order = 1,
                Owner = author,
                OwnerId = author.Id,
                Story = story,
                StoryId = story.Id,
                PublishedAt = DateTime.UtcNow,
                WorkBodyId = ObjectId.GenerateNewId()
            };
            Chapter chapter2 = new()

            {
                Id = chapter2Id,
                Title = "Chapter 2: Orbit",
                Order = 2,
                Owner = author,
                OwnerId = author.Id,
                Story = story,
                StoryId = story.Id,
                PublishedAt = DateTime.UtcNow,
                WorkBodyId = ObjectId.GenerateNewId()
            };

            seedContext.AddRange(author, story, chapter1, chapter2);
            await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = "*";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHttpContextAccessor();
        builder.Services.Configure<RouteOptions>(options => options.ConstraintMap["ulid"] = typeof(UlidRouteConstraint));
        builder.Services.AddPagination();
        builder.Services.AddScoped<LinkService>();
        builder.Services.AddScoped(_ => CreateContext(databaseName));
        builder.Services.AddScoped<EntityLoaderService>();
        builder.Services.AddScoped<ResolveTagLanding>();
        builder.Services.AddScoped<ListPublishedStories>();
        builder.Services.AddScoped<GetPublishedStory>();
        builder.Services.AddScoped<ListPublishedStoryChapters>();
        builder.Services.AddScoped<GetAuthor>();
        builder.Services.AddScoped<ListAuthors>();
        builder.Services.AddScoped<GetPublishedWorkMeta>();
        builder.Services.AddScoped<GetPublishedChapterContent>(_ => new GetPublishedChapterContent(workBodies: null!, CreateContext(databaseName)));
        builder.Services.AddScoped<GetPublishedStoryContent>(_ => new GetPublishedStoryContent(workBodies: null!, new EntityLoaderService(CreateContext(databaseName))));
        builder.Services.AddScoped<GetPublishedWorkContent>(_ => new GetPublishedWorkContent(workBodies: null!, CreateContext(databaseName)));
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.Converters.Add(new UlidJsonConverter());
            options.SerializerOptions.Converters.Add(new LinkedConverterFactory());
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, FictionApiJsonSerializerContext.Default);
        });

        await using WebApplication app = builder.Build();
        RouteGroupBuilder group = app.MapGroup("").AddEndpointFilter<DataShapingEndpointFilter>();

        IEndpoint[] endpoints =
        [
            new ListPublishedStories.Endpoint(),
            new GetPublishedStory.Endpoint(),
            new ListPublishedStoryChapters.Endpoint(),
            new GetAuthor.Endpoint(),
            new ListAuthors.Endpoint(),
            new GetPublishedWorkMeta.Endpoint(),
            new GetPublishedChapterContent.Endpoint(),
            new GetPublishedStoryContent.Endpoint(),
            new GetPublishedWorkContent.Endpoint()
        ];

        foreach (IEndpoint endpoint in endpoints)
        {
            endpoint.MapEndpoint(group).WithName(endpoint.Name);
        }

        await app.StartAsync(TestContext.Current.CancellationToken);

        string baseAddress = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        using HttpClient httpClient = new() { BaseAddress = new Uri(baseAddress) };

        // 1. Start at GET /stories with Fields projection omitting hasChapters/hasContent/authorId
        using HttpResponseMessage storiesResponse = await httpClient.GetAsync(
            new Uri("/stories?Fields=storyId,title", UriKind.Relative),
            TestContext.Current.CancellationToken);
        Assert.True(storiesResponse.IsSuccessStatusCode);
        using JsonDocument storiesDoc = JsonDocument.Parse(
            await storiesResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement storyItem = Assert.Single(storiesDoc.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("Navigable Odyssey", storyItem.GetProperty("title").GetString());
        Assert.False(storyItem.TryGetProperty("description", out _));
        Assert.False(storyItem.TryGetProperty("hasChapters", out _));

        Dictionary<string, string> storyItemLinks = storyItem.GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", storyItemLinks.Keys);
        Assert.Contains("author", storyItemLinks.Keys);
        Assert.Contains("chapters", storyItemLinks.Keys);
        Assert.DoesNotContain("content", storyItemLinks.Keys);

        // 2. Follow rel="author" -> GET /authors/{id} -> verify rel="stories"
        using HttpResponseMessage authorResponse = await httpClient.GetAsync(
            new Uri(storyItemLinks["author"]),
            TestContext.Current.CancellationToken);
        Assert.True(authorResponse.IsSuccessStatusCode);
        using JsonDocument authorDoc = JsonDocument.Parse(
            await authorResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Jane Navigator", authorDoc.RootElement.GetProperty("name").GetString());
        Dictionary<string, string> authorLinks = authorDoc.RootElement.GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", authorLinks.Keys);
        Assert.Contains("stories", authorLinks.Keys);
        Assert.Contains($"AuthorId={authorId}", authorLinks["stories"], StringComparison.OrdinalIgnoreCase);

        // 3. Follow rel="self" on story item -> GET /stories/{id} -> verify self, author, meta, chapters
        using HttpResponseMessage storyDetailResponse = await httpClient.GetAsync(
            new Uri(storyItemLinks["self"]),
            TestContext.Current.CancellationToken);
        Assert.True(storyDetailResponse.IsSuccessStatusCode);
        using JsonDocument storyDetailDoc = JsonDocument.Parse(
            await storyDetailResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Dictionary<string, string> storyDetailLinks = storyDetailDoc.RootElement.GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", storyDetailLinks.Keys);
        Assert.Contains("author", storyDetailLinks.Keys);
        Assert.Contains("meta", storyDetailLinks.Keys);
        Assert.Contains("chapters", storyDetailLinks.Keys);

        // 4. Follow rel="meta" -> GET /works/{id}/meta -> verify self, story, author
        using HttpResponseMessage metaResponse = await httpClient.GetAsync(
            new Uri(storyDetailLinks["meta"]),
            TestContext.Current.CancellationToken);
        Assert.True(metaResponse.IsSuccessStatusCode);
        using JsonDocument metaDoc = JsonDocument.Parse(
            await metaResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Dictionary<string, string> metaLinks = metaDoc.RootElement.GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", metaLinks.Keys);
        Assert.Contains("story", metaLinks.Keys);
        Assert.Contains("author", metaLinks.Keys);

        // 5. Follow rel="chapters" -> GET /stories/{id}/chapters -> verify collection rel="story" and chapter links
        using HttpResponseMessage chaptersResponse = await httpClient.GetAsync(
            new Uri(storyDetailLinks["chapters"]),
            TestContext.Current.CancellationToken);
        Assert.True(chaptersResponse.IsSuccessStatusCode);
        using JsonDocument chaptersDoc = JsonDocument.Parse(
            await chaptersResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Dictionary<string, string> chaptersCollectionLinks = chaptersDoc.RootElement.GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", chaptersCollectionLinks.Keys);
        Assert.Contains("story", chaptersCollectionLinks.Keys);

        JsonElement[] chaptersArray = [.. chaptersDoc.RootElement.GetProperty("data").EnumerateArray()];
        Assert.Equal(2, chaptersArray.Length);
        Dictionary<string, string> firstChapterLinks = chaptersArray[0].GetProperty("links").EnumerateArray()
            .ToDictionary(l => l.GetProperty("rel").GetString()!, l => l.GetProperty("href").GetString()!);
        Assert.Contains("self", firstChapterLinks.Keys);
        Assert.Contains("content", firstChapterLinks.Keys);
        Assert.Contains("story", firstChapterLinks.Keys);
        Assert.EndsWith($"/chapters/{chapter1Id}/content", firstChapterLinks["content"], StringComparison.OrdinalIgnoreCase);

        // 6. Verify adjacent chapter resolution & link building on GetPublishedChapterContent
        await using FictionDbContext verifyContext = CreateContext(databaseName);
        GetPublishedChapterContent chapterContentUseCase = new(workBodies: null!, verifyContext);
        (Ulid? prev1, Ulid? next1) = await chapterContentUseCase.GetAdjacentChapterIdsAsync(
            chapter1Id,
            storyId,
            bookId: null,
            TestContext.Current.CancellationToken);
        Assert.Null(prev1);
        Assert.Equal(chapter2Id, next1);

        (Ulid? prev2, Ulid? next2) = await chapterContentUseCase.GetAdjacentChapterIdsAsync(
            chapter2Id,
            storyId,
            bookId: null,
            TestContext.Current.CancellationToken);
        Assert.Equal(chapter1Id, prev2);
        Assert.Null(next2);
    }

    private static LinkService CreateLinkService()
    {
        FakeLinkGenerator linkGenerator = new();
        HttpContextAccessor httpContextAccessor = new() { HttpContext = new DefaultHttpContext() };

        return new LinkService(linkGenerator, httpContextAccessor);
    }

    private static Story CreatePublishedStory(
        Author owner,
        string title,
        StoryCompletionStatus completionStatus)
    {
        return new()
        {
            Title = title,
            Description = $"{title} story description.",
            OwnerId = owner.Id,
            Owner = owner,
            PublishedAt = DateTime.UtcNow,
            CompletionStatus = completionStatus
        };
    }


    private static FictionDbContext CreateContext(string? databaseName = null)
    {
        DbContextOptions<FictionDbContext> options = new DbContextOptionsBuilder<FictionDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString())
            .Options;

        return new FictionDbContext(options);
    }

    private sealed class FakeLinkGenerator : LinkGenerator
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
            string? page = values.TryGetValue(nameof(IPaginationSupport.Page), out object? pageValue)
                ? pageValue?.ToString()
                : "";

            string? pageSize = values.TryGetValue(nameof(IPaginationSupport.PageSize), out object? pageSizeValue)
                ? pageSizeValue?.ToString()
                : "";

            string tagKey = values.TryGetValue(nameof(ListPublishedStories.ListPublishedStoriesQuery.TagKey), out object? tagKeyValue)
                ? $"&TagKey={tagKeyValue}"
                : "";

            string fields = values.TryGetValue(nameof(ListPublishedStories.ListPublishedStoriesQuery.Fields), out object? fieldsValue)
                ? $"&Fields={fieldsValue}"
                : "";

            return $"/stories?page={page}&pageSize={pageSize}{tagKey}{fields}";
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
            string? page = values.TryGetValue(nameof(IPaginationSupport.Page), out object? pageValue)
                ? pageValue?.ToString()
                : "";

            string? pageSize = values.TryGetValue(nameof(IPaginationSupport.PageSize), out object? pageSizeValue)
                ? pageSizeValue?.ToString()
                : "";

            string tagKey = values.TryGetValue(nameof(ListPublishedStories.ListPublishedStoriesQuery.TagKey), out object? tagKeyValue)
                ? $"&TagKey={tagKeyValue}"
                : "";

            string fields = values.TryGetValue(nameof(ListPublishedStories.ListPublishedStoriesQuery.Fields), out object? fieldsValue)
                ? $"&Fields={fieldsValue}"
                : "";

            return $"https://example.test/stories?page={page}&pageSize={pageSize}{tagKey}{fields}";
        }
    }
}
