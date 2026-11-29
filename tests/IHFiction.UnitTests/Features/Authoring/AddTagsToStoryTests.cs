using System.ComponentModel.DataAnnotations;
using System.Reflection;

using IHFiction.Data.Searching.Domain;
using IHFiction.FictionApi.Features.Authoring;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for AddTagsToStory functionality
/// Tests request validation, response model construction, tag parsing, and authorization logic
/// </summary>
public class AddTagsToStoryTests
{
    [Fact]
    public void AddTagsToStoryBody_AllowsUpToTwoHundredTags()
    {
        PropertyInfo? property = typeof(AddTagsToStory.AddTagsToStoryBody).GetProperty(nameof(AddTagsToStory.AddTagsToStoryBody.Tags));
        MaxLengthAttribute maximumLength = Assert.Single(property!.GetCustomAttributes(typeof(MaxLengthAttribute), false).Cast<MaxLengthAttribute>());

        Assert.Equal(200, maximumLength.Length);
    }

    [Fact]
    public void AddTagsToStoryResponse_CanBeCreated()
    {
        // Arrange
        Ulid storyId = Ulid.NewUlid();
        List<AddTagsToStory.AddedTagItem> addedTags =

        [
            new("genre", null, "fantasy", true),
            new("theme", null, "adventure", false)
        ];
        // Act
        AddTagsToStory.AddTagsToStoryResponse response = new(
            storyId,
            "My Story",
            addedTags,
            5);

        // Assert
        Assert.Equal(storyId, response.StoryId);
        Assert.Equal("My Story", response.StoryTitle);
        Assert.Equal(2, response.Tags.Count);
        Assert.Equal(5, response.TotalTags);
        Assert.Equal("genre", response.Tags[0].Category);
        Assert.Equal("fantasy", response.Tags[0].Value);
        Assert.True(response.Tags[0].IsNew);
        Assert.False(response.Tags[1].IsNew);
    }


    [Theory]
    [InlineData("Universe", null, "Harry Potter", "universe:harrypotter")]
    [InlineData("genre", "Urban Fantasy", "Magic-Punk", "genre:urbanfantasy:magicpunk")]
    public void Tag_NormalizedKey_IsStableAcrossDisplayFormatting(
        string category,
        string? subcategory,
        string value,
        string expected)
    {
        Assert.Equal(expected, Data.Searching.Domain.Tag.BuildNormalizedKey(category, subcategory, value));
    }

    [Fact]
    public void CanonicalTag_Rename_UpdatesDisplayValuesAndNormalizedKey()
    {
        CanonicalTag tag = Data.Searching.Domain.Tag.CreateCanonical("genre", null, "Sci Fi");

        tag.Rename("Genre", "Speculative", "Science-Fiction");

        Assert.Equal("Genre", tag.Category);
        Assert.Equal("Speculative", tag.Subcategory);
        Assert.Equal("Science-Fiction", tag.Value);
        Assert.Equal("genre:speculative:sciencefiction", tag.NormalizedKey);
    }
}
