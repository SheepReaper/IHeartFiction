using IHFiction.Data.Searching.Domain;

namespace IHFiction.FictionApi.Features.Discovery;

internal static class TagCanonicalizationService
{
    public static string BuildKey(string category, string? subcategory, string value)
    {
        return Tag.BuildNormalizedKey(category, subcategory, value);
    }


    public static bool Matches(string categoryA, string? subcategoryA, string valueA, string categoryB, string? subcategoryB, string valueB)
    {
        return string.Equals(BuildKey(categoryA, subcategoryA, valueA), BuildKey(categoryB, subcategoryB, valueB), StringComparison.OrdinalIgnoreCase);
    }

}
