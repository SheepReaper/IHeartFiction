namespace IHFiction.SharedWeb.Features.Authoring;

public static class TagInputParser
{
    private static readonly char[] Separators = [',', ';', '\r', '\n'];

    public static IReadOnlyList<string> Parse(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        List<string> tags = [];
        HashSet<string> normalizedKeys = [with(StringComparer.Ordinal)];

        foreach (string candidate in input.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string normalizedKey = Normalize(candidate);
            if (normalizedKey.Length > 0 && normalizedKeys.Add(normalizedKey))
            {
                tags.Add(candidate);
            }
        }

        return tags;
    }

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return string.Concat(value.Where(static character => character == ':' || char.IsLetterOrDigit(character))
            .Select(char.ToLowerInvariant));
    }
}
