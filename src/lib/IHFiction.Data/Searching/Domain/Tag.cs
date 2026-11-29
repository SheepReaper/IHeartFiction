using IHFiction.Data.Stories.Domain;
using IHFiction.SharedKernel.Entities;

namespace IHFiction.Data.Searching.Domain;

public abstract class Tag : DomainUlidEntityWithTimestamp
{
    public string Category { get; set; } = default!;
    public string? Subcategory { get; set; }
    public string Value { get; set; } = default!;
    public string NormalizedKey { get; private set; } = default!;


    public ICollection<Work> Works => field ??= [];

    public virtual Tag ResolveCanonical()
    {
        return this;
    }


    public static CanonicalTag CreateCanonical(string category, string? subcategory, string value)
    {
        CanonicalTag tag = new();
        tag.Rename(category, subcategory, value);
        return tag;
    }

    public static SynonymTag CreateSynonym(
        CanonicalTag canonicalTag,
        string category,
        string? subcategory,
        string value)
    {
        ArgumentNullException.ThrowIfNull(canonicalTag);

        SynonymTag tag = new()

        {
            CanonicalTag = canonicalTag,
            CanonicalTagId = canonicalTag.Id
        };
        tag.Rename(category, subcategory, value);
        return tag;
    }

    public void Rename(string category, string? subcategory, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        Category = category;
        Subcategory = string.IsNullOrWhiteSpace(subcategory) ? null : subcategory;
        Value = value;
        NormalizedKey = BuildNormalizedKey(Category, Subcategory, Value);
    }

    public static string BuildNormalizedKey(string category, string? subcategory, string value)
    {
        static string Normalize(string component)
        {
            return string.Concat(
            component.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant));
        }


        string[] components = string.IsNullOrWhiteSpace(subcategory)
            ? [category, value]
            : [category, subcategory, value];

        return string.Join(':', components.Select(Normalize));
    }

    public override string ToString()
    {
        return Subcategory is null ? $"{Category}:{Value}" : $"{Category}:{Subcategory}:{Value}";
    }

}
