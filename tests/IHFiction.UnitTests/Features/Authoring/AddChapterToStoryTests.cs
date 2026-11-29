using IHFiction.FictionApi.Features.Authoring;

using MongoDB.Bson;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for AddChapterToStory functionality
/// Tests request validation and response model construction
/// </summary>
public class AddChapterToStoryTests
{
    [Fact]
    public void AddChapterToStoryResponse_CanBeCreated()
    {
        // Arrange
        Ulid chapterId = Ulid.NewUlid();
        ObjectId contentId = ObjectId.GenerateNewId();
        Ulid storyId = Ulid.NewUlid();
        DateTime chapterCreatedAt = DateTime.UtcNow;
        DateTime chapterUpdatedAt = DateTime.UtcNow;
        DateTime storyUpdatedAt = DateTime.UtcNow.AddMinutes(1);
        string content = "This is the chapter content.";
        string note1 = "Author's note";
        string note2 = "Additional note";
        DateTime contentUpdatedAt = DateTime.UtcNow;
        DateTime contentPublishedAt = DateTime.UtcNow;

        // Act
        CreateStoryChapter.CreateStoryChapterResponse response = new(
            storyId,
            "Test Story",
            storyUpdatedAt,
            chapterId,
            "Chapter 1: The Beginning",
            chapterCreatedAt,
            contentPublishedAt,
            chapterUpdatedAt,
            contentId,
            content,
            note1,
            note2,
            contentUpdatedAt
        );

        // Assert
        Assert.Equal(chapterId, response.ChapterId);
        Assert.Equal("Chapter 1: The Beginning", response.ChapterTitle);
        Assert.Equal(contentId, response.ContentId);
        Assert.Equal(storyId, response.StoryId);
        Assert.Equal("Test Story", response.StoryTitle);
        Assert.Equal(chapterCreatedAt, response.ChapterCreatedAt);
        Assert.Equal(storyUpdatedAt, response.StoryUpdatedAt);
    }


}
