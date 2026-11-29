using System.ComponentModel.DataAnnotations;
using System.Reflection;

using IHFiction.FictionApi.Features.Authoring;
using IHFiction.SharedKernel.Validation;

namespace IHFiction.UnitTests.Features.Authoring;

/// <summary>
/// Unit tests for CreateStory functionality.
/// These tests focus on configuration verification and basic integration testing.
/// Detailed validation logic is tested in ValidationAttributeTests.
/// </summary>
public class CreateStoryTests
{
    [Fact]
    public void CreateStoryRequest_Title_HasCorrectValidationAttributes()
    {
        // Arrange
        PropertyInfo? titleProperty = typeof(CreateStory.CreateStoryBody)
            .GetProperty(nameof(CreateStory.CreateStoryBody.Title));

        // Act
        object[]? attributes = titleProperty?.GetCustomAttributes(true);

        // Assert
        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is RequiredAttribute);
        Assert.Contains(attributes, static a => a is StringLengthAttribute);
        Assert.Contains(attributes, static a => a is NoExcessiveWhitespaceAttribute);
        Assert.Contains(attributes, static a => a is NoHarmfulContentAttribute);

        // Verify StringLength configuration
        StringLengthAttribute stringLengthAttr = attributes.OfType<StringLengthAttribute>().First();
        Assert.Equal(200, stringLengthAttr.MaximumLength);
        Assert.Equal(1, stringLengthAttr.MinimumLength);

        // Verify NoExcessiveWhitespace configuration
        NoExcessiveWhitespaceAttribute whitespaceAttr = attributes.OfType<NoExcessiveWhitespaceAttribute>().First();
        Assert.Equal(3, whitespaceAttr.MaxConsecutiveWhitespace);
    }

    [Fact]
    public void CreateStoryRequest_Description_HasCorrectValidationAttributes()
    {
        // Arrange
        PropertyInfo? descriptionProperty = typeof(CreateStory.CreateStoryBody)
            .GetProperty(nameof(CreateStory.CreateStoryBody.Description));

        // Act
        object[]? attributes = descriptionProperty?.GetCustomAttributes(true);

        // Assert
        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is RequiredAttribute);
        Assert.Contains(attributes, static a => a is StringLengthAttribute);
        Assert.Contains(attributes, static a => a is NoExcessiveWhitespaceAttribute);
        Assert.Contains(attributes, static a => a is NoHarmfulContentAttribute);

        // Verify StringLength configuration
        StringLengthAttribute stringLengthAttr = attributes.OfType<StringLengthAttribute>().First();
        Assert.Equal(2000, stringLengthAttr.MaximumLength);
        Assert.Equal(10, stringLengthAttr.MinimumLength);

        // Verify NoExcessiveWhitespace configuration
        NoExcessiveWhitespaceAttribute whitespaceAttr = attributes.OfType<NoExcessiveWhitespaceAttribute>().First();
        Assert.Equal(5, whitespaceAttr.MaxConsecutiveWhitespace);
    }


}
