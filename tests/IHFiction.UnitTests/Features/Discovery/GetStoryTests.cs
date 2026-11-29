using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Features.Discovery;

namespace IHFiction.UnitTests.Features.Discovery;

/// <summary>
/// Unit tests for GetStory functionality
/// Tests the endpoint constants and basic functionality patterns
/// </summary>
public class GetStoryTests
{
    [Fact]
    public void GetStoryResponse_CanBeCreated()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        Ulid ownerId = Ulid.NewUlid();
        Ulid authorId = Ulid.NewUlid();
        DateTime now = DateTime.UtcNow;
        GetPublishedStory.StoryAuthor[] authors = [new GetPublishedStory.StoryAuthor(authorId, "Test Author")];
        GetPublishedStory.StoryTag[] tags = [new GetPublishedStory.StoryTag("Genre", null, "Fantasy")];

        // Act
        GetPublishedStory.GetPublishedStoryResponse response = new(
            id,
            "Test Story",
            "Test Description",
            now,
            true,
            now,
            now.AddDays(-1),
            ownerId,
            "Owner Name",
            StoryType.SingleBody,
            false,
            authors,
            tags,
            [],
            []);

        // Assert
        Assert.Equal(id, response.Id);
        Assert.Equal("Test Story", response.Title);
        Assert.Equal("Test Description", response.Description);
        Assert.Equal(now, response.PublishedAt);
        Assert.True(response.IsPublished);
        Assert.Equal(now, response.UpdatedAt);
        Assert.Equal(now.AddDays(-1), response.CreatedAt);
        Assert.Equal(ownerId, response.OwnerId);
        Assert.Equal("Owner Name", response.OwnerName);
        Assert.Single(response.Authors);
        Assert.Single(response.Tags);
    }

    [Fact]
    public void StoryAuthor_CanBeCreated()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        string name = "Test Author";

        // Act
        GetPublishedStory.StoryAuthor author = new(id, name);

        // Assert
        Assert.Equal(id, author.Id);
        Assert.Equal(name, author.Name);
    }

    [Fact]
    public void GetStoryResponse_WithEmptyCollections_WorksCorrectly()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        Ulid ownerId = Ulid.NewUlid();
        DateTime now = DateTime.UtcNow;
        GetPublishedStory.StoryAuthor[] emptyAuthors = Array.Empty<GetPublishedStory.StoryAuthor>();
        GetPublishedStory.StoryTag[] emptyTags = Array.Empty<GetPublishedStory.StoryTag>();

        // Act
        GetPublishedStory.GetPublishedStoryResponse response = new(
            id,
            "Test Story",
            "Test Description",
            null,
            false,
            now,
            now.AddDays(-1),
            ownerId,
            "Owner Name",
            StoryType.SingleBody,
            false,
            emptyAuthors,
            emptyTags,
            [],
            []);

        // Assert
        Assert.Equal(id, response.Id);
        Assert.Null(response.PublishedAt);
        Assert.False(response.IsPublished);
        Assert.Empty(response.Authors);
        Assert.Empty(response.Tags);
    }

    [Fact]
    public void GetStoryResponse_WithMultipleAuthorsAndTags_WorksCorrectly()
    {
        // Arrange
        Ulid id = Ulid.NewUlid();
        Ulid ownerId = Ulid.NewUlid();
        DateTime now = DateTime.UtcNow;
        GetPublishedStory.StoryAuthor[] authors =
        [
            new GetPublishedStory.StoryAuthor(Ulid.NewUlid(), "Author One"),
            new GetPublishedStory.StoryAuthor(Ulid.NewUlid(), "Author Two")
        ];
        GetPublishedStory.StoryTag[] tags =
        [
            new GetPublishedStory.StoryTag("Genre", null, "Fantasy"),
            new GetPublishedStory.StoryTag("Content", "Warning", "Violence"),
            new GetPublishedStory.StoryTag("Rating", null, "Teen")
        ];

        // Act
        GetPublishedStory.GetPublishedStoryResponse response = new(
            id,
            "Collaborative Story",
            "A story with multiple authors and tags",
            now,
            true,
            now,
            now.AddDays(-1),
            ownerId,
            "Primary Owner",
            StoryType.MultiChapter,
            true,
            authors,
            tags,
            [],
            []);

        // Assert
        Assert.Equal(2, response.Authors.Count());
        Assert.Equal(3, response.Tags.Count());
    }
}
