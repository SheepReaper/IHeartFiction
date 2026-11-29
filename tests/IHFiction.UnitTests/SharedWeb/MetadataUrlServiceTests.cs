using FluentAssertions;

using IHFiction.SharedWeb.Configuration;
using IHFiction.SharedWeb.Services;

using Microsoft.Extensions.Options;

namespace IHFiction.UnitTests.SharedWeb;

public sealed class MetadataUrlServiceTests
{
    private static readonly Uri BaseUri = new("https://example.test/");

    [Fact]
    public void ToAbsolute_WithRelativePath_ReturnsAbsoluteUrl()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute("/images/cover.png?size=lg#v1");

        result.Should().Be("https://example.test/images/cover.png#v1");
    }

    [Fact]
    public void ToAbsolute_WithRelativePathAndPreserveQueryParameters_ReturnsAbsoluteUrlWithQuery()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute("/images/cover.png?size=lg#v1", preserveQueryParameters: true);

        result.Should().Be("https://example.test/images/cover.png?size=lg#v1");
    }

    [Fact]
    public void ToAbsolute_WithWhitespace_ReturnsBaseUrl()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute("   ");

        result.Should().Be("https://example.test/");
    }

    [Fact]
    public void ToAbsolute_WithAbsoluteHttpUrl_RemovesQueryParameters()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute("https://cdn.example.test/cover.png?size=lg#v1");

        result.Should().Be("https://cdn.example.test/cover.png#v1");
    }

    [Fact]
    public void ToAbsolute_WithAbsoluteHttpUrlAndPreserveQueryParameters_PreservesInput()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute("https://cdn.example.test/cover.png?size=lg#v1", preserveQueryParameters: true);

        result.Should().Be("https://cdn.example.test/cover.png?size=lg#v1");
    }

    [Fact]
    public void ToAbsolute_WithFileUri_ResolvesAgainstBaseUrl()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute(new Uri("file:///images/cover.png?size=lg#v1"));

        result.Should().Be("https://example.test/images/cover.png#v1");
    }

    [Fact]
    public void ToAbsolute_WithFileUriAndPreserveQueryParameters_ResolvesAgainstBaseUrlWithQuery()
    {
        MetadataUrlService sut = CreateSut();

        string result = sut.ToAbsolute(new Uri("file:///images/cover.png?size=lg#v1"), preserveQueryParameters: true);

        result.Should().Be("https://example.test/images/cover.png?size=lg#v1");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("vbscript:msgbox(\"x\")")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    public void ToAbsolute_WithUnsupportedAbsoluteScheme_Throws(string input)
    {
        MetadataUrlService sut = CreateSut();

        Func<string> act = () => sut.ToAbsolute(new Uri(input, UriKind.Absolute));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Metadata URLs must use HTTP(S) or be relative paths.");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("vbscript:msgbox(\"x\")")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    public void ToAbsoluteOrNull_WithUnsupportedAbsoluteScheme_ReturnsNull(string input)
    {
        MetadataUrlService sut = CreateSut();

        string? result = sut.ToAbsoluteOrNull(input);

        result.Should().BeNull();
    }

    [Fact]
    public void ToAbsoluteOrNull_WithUnsupportedUri_ReturnsNull()
    {
        MetadataUrlService sut = CreateSut();

        string? result = sut.ToAbsoluteOrNull(new Uri("data:text/plain;base64,SGVsbG8=", UriKind.Absolute));

        result.Should().BeNull();
    }

    [Fact]
    public void ToAbsoluteOrNull_WithPreserveQueryParameters_ReturnsAbsoluteUrlWithQuery()
    {
        MetadataUrlService sut = CreateSut();

        string? result = sut.ToAbsoluteOrNull("/images/cover.png?size=lg#v1", preserveQueryParameters: true);

        result.Should().Be("https://example.test/images/cover.png?size=lg#v1");
    }

    private static MetadataUrlService CreateSut()
    {
        return new(Options.Create(new SiteUrlOptions { BaseUrl = BaseUri }));
    }

}
