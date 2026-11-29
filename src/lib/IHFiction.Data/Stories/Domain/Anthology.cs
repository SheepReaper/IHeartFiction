namespace IHFiction.Data.Stories.Domain;

public sealed class Anthology : Work
{
    public string Description { get; set; } = default!;

    public IList<Story> Stories { get; } = [];
}
