namespace IHFiction.Data.Authors.Domain;

public sealed class Profile
{
    public string? Bio { get; set; }

    public ICollection<SocialLink> SocialLinks { get; } = [];
}

public sealed class SocialLink
{
    public string Type { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}