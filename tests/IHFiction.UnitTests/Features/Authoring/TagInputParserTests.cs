using IHFiction.SharedWeb.Features.Authoring;

namespace IHFiction.UnitTests.Features.Authoring;

public sealed class TagInputParserTests
{
    [Fact]
    public void Parse_SeparatesNewlinesCommasAndSemicolonsButPreservesSpaces()
    {
        const string input = "genre:Science Fiction, theme:Found Family;warning:Graphic Violence\r\nuniverse:Alternate Earth";

        IReadOnlyList<string> tags = TagInputParser.Parse(input);

        Assert.Equal(
            ["genre:Science Fiction", "theme:Found Family", "warning:Graphic Violence", "universe:Alternate Earth"],
            tags);
    }

    [Fact]
    public void Parse_RemovesEmptyAndEquivalentDuplicateValues()
    {
        const string input = "genre:Science Fiction,, Genre:science-fiction ;\n";

        IReadOnlyList<string> tags = TagInputParser.Parse(input);

        Assert.Equal(["genre:Science Fiction"], tags);
    }
}
