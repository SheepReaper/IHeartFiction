using IHFiction.FictionApi.Features.Authoring;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for PublishStory functionality
/// Tests response model construction and error codes
/// </summary>
public class PublishWorkTests
{
    [Fact]
    public void PublishStoryResponse_WithChapters_ShowsCorrectStructure()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        DateTime publishedAt = DateTime.UtcNow;
        DateTime updatedAt = DateTime.UtcNow.AddMinutes(1);

        // Act
        PublishWork.PublishWorkResponse response = new(
            storyId,
            "Chapter-based Story",
            "A story with chapters",
            publishedAt,
            updatedAt,
            false, // HasContent
            true,  // HasChapters
            5);    // ChapterCount

        // Assert
        Assert.False(response.HasContent);
        Assert.True(response.HasChildren);
        Assert.Equal(5, response.ChildCount);
    }

    [Fact]
    public void PublishStoryResponse_WithBooks_ShowsCorrectStructure()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        DateTime publishedAt = DateTime.UtcNow;
        DateTime updatedAt = DateTime.UtcNow.AddMinutes(1);

        // Act
        PublishWork.PublishWorkResponse response = new(
            storyId,
            "Series Story",
            "A story series with books",
            publishedAt,
            updatedAt,
            false, // HasContent
            false, // HasChapters
            0);    // ChapterCount (books have their own chapters)

        // Assert
        Assert.False(response.HasContent);
        Assert.False(response.HasChildren);
        Assert.Equal(0, response.ChildCount);
    }
}
