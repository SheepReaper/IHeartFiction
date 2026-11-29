using FluentAssertions;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Features.Discovery;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Pagination;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.IntegrationTests.Features.Discovery;

/// <summary>
/// Integration tests for ListAuthors functionality
/// Tests the complete use case handler with database to ensure story counts are correct
/// </summary>
public class ListAuthorsTests : BaseIntegrationTest, IConfigureServices<ListAuthorsTests>, IAsyncLifetime
{
    private readonly FictionDbContext _dbContext;
    private readonly IPaginationService _paginationService;
    private readonly ListAuthors _useCase;

    public ListAuthorsTests(IntegrationTestWebAppFactory factory) : base(factory)
    {
        _dbContext = _scope.ServiceProvider.GetKeyedService<FictionDbContext>(nameof(ListAuthorsTests)) ?? throw new Exception("DbContext not found");
        _paginationService = _scope.ServiceProvider.GetRequiredService<IPaginationService>();
        _useCase = new ListAuthors(_dbContext, _paginationService);
    }

    [Fact]
    public async Task HandleAsync_WithStoryAndChapters_CountsOnlyStoriesNotChapters()
    {
        // Arrange - This test validates the fix for the issue where chapters were being counted as separate stories
        Guid userId = Guid.NewGuid();
        string authorName = "Test Author";
        string bio = "Test bio";
        DateTime updatedAt = DateTime.UtcNow;

        Author author = new()

        {
            UserId = userId,
            Name = authorName,
            UpdatedAt = updatedAt,
            Profile = new Profile { Bio = bio }
        };

        // Create a published story with published chapters
        Story story = new()

        {
            Title = "My Published Story",
            Description = "A story with chapters",
            Owner = author,
            UpdatedAt = DateTime.UtcNow,
            PublishedAt = DateTime.UtcNow.AddDays(-1)
        };
        _ = new
        Chapter()

        {
            Title = "Chapter 1",
            Owner = author,
            UpdatedAt = DateTime.UtcNow,
            Story = story,
            StoryId = story.Id,
            PublishedAt = DateTime.UtcNow.AddDays(-1)
        };
        _ = new
        Chapter()

        {
            Title = "Chapter 2",
            Owner = author,
            UpdatedAt = DateTime.UtcNow,
            Story = story,
            StoryId = story.Id,
            PublishedAt = DateTime.UtcNow.AddDays(-1)
        };

        // Add story and chapters to author's owned works (simulating what the database would do)
        author.Works.Add(story);

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        ListAuthors.ListAuthorsQuery query = new();
        Result<PagedCollection<ListAuthors.ListAuthorsItem>> result = await _useCase.HandleAsync(query, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.IsSuccess.Should().BeTrue();
        PagedCollection<ListAuthors.ListAuthorsItem> response = result.Value!;

        // Should have 1 author
        response.Data.Should().HaveCount(1);

        ListAuthors.ListAuthorsItem authorItem = response.Data.First();
        authorItem.Name.Should().Be(authorName);

        // The counts should only include the Story, not the Chapters
        authorItem.TotalStories.Should().Be(1, "only the Story should be counted, not the Chapters");
        authorItem.PublishedStories.Should().Be(1, "only the published Story should be counted, not the published Chapters");
    }

    [Fact]
    public async Task HandleAsync_WithUnpublishedStoryAndPublishedChapters_DoesNotIncludeAuthor()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string authorName = "Test Author";
        string bio = "Test bio";
        DateTime updatedAt = DateTime.UtcNow;

        Author author = new()

        {
            UserId = userId,
            Name = authorName,
            UpdatedAt = updatedAt,
            Profile = new Profile { Bio = bio }
        };

        // Create an unpublished story with published chapters
        Story story = new()

        {
            Title = "My Unpublished Story",
            Description = "A story with chapters",
            Owner = author,
            UpdatedAt = DateTime.UtcNow,
            PublishedAt = null // Not published
        };

        Chapter chapter1 = new()

        {
            Title = "Chapter 1",
            Owner = author,
            UpdatedAt = DateTime.UtcNow,
            Story = story,
            StoryId = story.Id,
            PublishedAt = DateTime.UtcNow.AddDays(-1) // Published, but parent story is not
        };

        author.OwnedWorks.Add(story);
        author.OwnedWorks.Add(chapter1);

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        ListAuthors.ListAuthorsQuery query = new();
        Result<PagedCollection<ListAuthors.ListAuthorsItem>> result = await _useCase.HandleAsync(query, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeNull();
        result.IsSuccess.Should().BeTrue();
        PagedCollection<ListAuthors.ListAuthorsItem> response = result.Value!;

        // Author should not be included because they don't have any published Stories
        // (having published Chapters doesn't count)
        response.Data.Should().BeEmpty("author should not be included without a published Story");
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1013:Public method should be marked as test", Justification = "This method implements IConfigureServices<T>")]
    public static void ConfigureServices(IServiceCollection services)
    {
        services.AddKeyedTestFictionDbContext<ListAuthorsTests>();
    }

    public async ValueTask InitializeAsync()
    {
        if (_dbContext.Database.GetPendingMigrations().Any())
        {
            await _dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        // Close all connections before deleting database
        await _dbContext.Database.CloseConnectionAsync();

        // Use EnsureDeletedAsync for proper async database deletion
        await _dbContext.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);

        await _dbContext.DisposeAsync();

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
