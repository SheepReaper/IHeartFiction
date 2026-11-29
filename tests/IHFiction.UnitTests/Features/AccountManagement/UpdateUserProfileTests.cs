using System.ComponentModel.DataAnnotations;
using System.Reflection;

using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Features.AccountManagement;
using IHFiction.SharedKernel.Validation;

namespace IHFiction.UnitTests.Features.AccountManagement;

public class UpdateUserProfileTests
{
    [Fact]
    public void UpdateOwnUserProfileBody_Name_HasRequiredAttribute()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("Name");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(property);
        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is RequiredAttribute);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_Name_HasCorrectStringLength()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("Name");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(attributes);
        StringLengthAttribute? stringLengthAttr = attributes.OfType<StringLengthAttribute>().FirstOrDefault();
        Assert.NotNull(stringLengthAttr);
        Assert.Equal(100, stringLengthAttr.MaximumLength);
        Assert.Equal(1, stringLengthAttr.MinimumLength);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_Name_HasNoExcessiveWhitespace()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("Name");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is NoExcessiveWhitespaceAttribute);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_Name_HasNoHarmfulContent()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("Name");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is NoHarmfulContentAttribute);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_GravatarEmail_HasEmailAddressAttribute()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("GravatarEmail");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(property);
        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is EmailAddressAttribute);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_GravatarEmail_HasCorrectStringLength()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("GravatarEmail");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(attributes);
        StringLengthAttribute? stringLengthAttr = attributes.OfType<StringLengthAttribute>().FirstOrDefault();
        Assert.NotNull(stringLengthAttr);
        Assert.Equal(256, stringLengthAttr.MaximumLength);
    }

    [Fact]
    public void UpdateOwnUserProfileBody_GravatarEmail_HasNoHarmfulContent()
    {
        PropertyInfo? property = typeof(UpdateOwnUserProfile.UpdateOwnUserProfileBody).GetProperty("GravatarEmail");
        object[]? attributes = property?.GetCustomAttributes(true);

        Assert.NotNull(attributes);
        Assert.Contains(attributes, static a => a is NoHarmfulContentAttribute);
    }
}

public class UpdateUserProfileSanitizationTests
{
    [Fact]
    public void SanitizeText_NormalizesExcessiveWhitespace()
    {
        string result = InputSanitizationService.SanitizeText("Hello  World");

        Assert.NotNull(result);
        Assert.DoesNotContain("  ", result);
    }

    [Fact]
    public void SanitizeOptionalText_ReturnsNullForEmptyInput()
    {
        string? result = InputSanitizationService.SanitizeOptionalText(string.Empty);

        Assert.Null(result);
    }

    [Fact]
    public void SanitizeOptionalText_ReturnsNullForNullInput()
    {
        string? result = InputSanitizationService.SanitizeOptionalText(null);

        Assert.Null(result);
    }

    [Fact]
    public void SanitizeOptionalText_ReturnsValueForValidEmail()
    {
        string? result = InputSanitizationService.SanitizeOptionalText("user@example.com");

        Assert.Equal("user@example.com", result);
    }
}
