using IHFiction.FictionApi.Features.Authoring;
using IHFiction.SharedKernel.Pagination;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for GetOwnStories functionality
/// Tests request validation and response model construction
/// </summary>
public class GetOwnStoriesTests
{
    [Fact]
    public void AuthorStoryItem_CanBeCreated()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        DateTime now = DateTime.UtcNow;
        string[] collaboratorNames = ["Collaborator One", "Collaborator Two"];
        string[] tags = ["fantasy", "adventure"];

        // Act
        GetOwnStories.AuthorStoryItem item = new(
            id,
            "Test Story",
            "Test Description",
            now,
            true,
            now,
            now.AddDays(-1),
            true,
            collaboratorNames,
            tags,
            false,
            true,
            false,
            false,
            true);

        // Assert
        Assert.Equal(id, item.Id);
        Assert.Equal("Test Story", item.Title);
        Assert.Equal("Test Description", item.Description);
        Assert.Equal(now, item.PublishedAt);
        Assert.True(item.IsPublished);
        Assert.True(item.IsOwned);
        Assert.Equal(2, item.CollaboratorNames.Count());
        Assert.Equal(2, item.Tags.Count());
        Assert.True(item.HasContent);
        Assert.False(item.HasChapters);
        Assert.False(item.HasBooks);
        Assert.True(item.IsValid);
    }

    [Fact]
    public void AuthorStoryItem_WithCollaborativeStory_ShowsCorrectOwnership()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        DateTime now = DateTime.UtcNow;
        string[] collaboratorNames = ["Story Owner"];
        string[] tags = ["collaborative"];

        // Act
        GetOwnStories.AuthorStoryItem item = new(
            id,
            "Collaborative Story",
            "A story where I'm a collaborator",
            null,
            false,
            now,
            now.AddDays(-1),
            false, // Not owned by current author
            collaboratorNames,
            tags,
            false,
            false,
            true,
            false,
            true);

        // Assert
        Assert.False(item.IsOwned);
        Assert.False(item.IsPublished);
        Assert.Single(item.CollaboratorNames);
        Assert.Equal("Story Owner", item.CollaboratorNames.First());
    }

    [Fact]
    public void PaginatedCollectionResponse_CanBeCreated()
    {
        // Arrange
        GetOwnStories.AuthorStoryItem[] stories =
        [
            new GetOwnStories.AuthorStoryItem(
                Ulid.NewUlid(),
                "Story 1",
                "Description 1",
                DateTime.UtcNow,
                true,
                DateTime.UtcNow,
                DateTime.UtcNow.AddDays(-1),
                true,
                ["Collaborator 1"],
                ["tag1"],
                false,
                true,
                false,
                false,
                true)
        ];

        // Act
        PagedCollection<GetOwnStories.AuthorStoryItem> response = new(
            stories.AsQueryable(),
            25,
            2,
            10);

        // Assert
        Assert.Single(response.Data);
        Assert.Equal(25, response.TotalCount);
        Assert.Equal(2, response.CurrentPage);
        Assert.Equal(10, response.PageSize);
        Assert.Equal(3, response.TotalPages);
        Assert.True(response.HasNextPage);
        Assert.True(response.HasPreviousPage);
    }

    [Fact]
    public void PaginatedCollectionResponse_WithFirstPage_HasCorrectPaginationFlags()
    {
        // Arrange
        GetOwnStories.AuthorStoryItem[] stories = Array.Empty<GetOwnStories.AuthorStoryItem>();

        // Act
        PagedCollection<GetOwnStories.AuthorStoryItem> response = new(
            stories.AsQueryable(),
            15,
            1,
            10);

        // Assert
        Assert.True(response.HasNextPage);
        Assert.False(response.HasPreviousPage);
    }

    [Fact]
    public void PaginatedCollectionResponse_WithLastPage_HasCorrectPaginationFlags()
    {
        // Arrange
        GetOwnStories.AuthorStoryItem[] stories = Array.Empty<GetOwnStories.AuthorStoryItem>();

        // Act
        PagedCollection<GetOwnStories.AuthorStoryItem> response = new(
            stories.AsQueryable(),
            15,
            2,
            10);

        // Assert
        Assert.False(response.HasNextPage);
        Assert.True(response.HasPreviousPage);
    }
}
