using IHFiction.FictionApi.Features.Authoring;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for UnpublishStory functionality
/// Tests response model construction and error codes
/// </summary>
public class UnpublishStoryTests
{
    [Fact]
    public void UnpublishStoryResponse_WithChapters_ShowsCorrectStructure()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        DateTime updatedAt = DateTime.UtcNow;

        // Act
        UnpublishStory.UnpublishStoryResponse response = new(
            storyId,
            "Chapter-based Story",
            "A story with chapters",
            updatedAt,
            false, // HasContent
            true,  // HasChapters
            false, // HasBooks
            3);    // ChapterCount

        // Assert
        Assert.False(response.HasContent);
        Assert.True(response.HasChapters);
        Assert.False(response.HasBooks);
        Assert.Equal(3, response.ChapterCount);
    }

    [Fact]
    public void UnpublishStoryResponse_WithBooks_ShowsCorrectStructure()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        DateTime updatedAt = DateTime.UtcNow;

        // Act
        UnpublishStory.UnpublishStoryResponse response = new(
            storyId,
            "Series Story",
            "A story series with books",
            updatedAt,
            false, // HasContent
            false, // HasChapters
            true,  // HasBooks
            0);    // ChapterCount (books have their own chapters)

        // Assert
        Assert.False(response.HasContent);
        Assert.False(response.HasChapters);
        Assert.True(response.HasBooks);
        Assert.Equal(0, response.ChapterCount);
    }
}
