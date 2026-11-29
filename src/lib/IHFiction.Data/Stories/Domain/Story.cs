using MongoDB.Bson;

namespace IHFiction.Data.Stories.Domain;

public sealed class Story : Work
{
    public string Description { get; set; } = default!;

    public StoryCompletionStatus CompletionStatus { get; set; } = StoryCompletionStatus.InProgress;

    public StoryCover? Cover { get; set; }

    public ObjectId? WorkBodyId { get; set; }

    public IList<Chapter> Chapters { get; } = [];

    public IList<Book> Books { get; } = [];

    public ICollection<Anthology> Anthologies { get; } = [];

    public bool HasContent => WorkBodyId?.Timestamp != default;
    public bool HasCoverImage => Cover is not null;
    public bool HasChapters => Chapters.Count > 0;
    public bool HasBooks => Books.Count > 0;
    public bool IsValid => !(HasContent || HasChapters || HasBooks) // New story
        || (HasContent && !(HasChapters || HasBooks)) // One shot
        || (HasChapters && !(HasContent || HasBooks)) // Normal story (serial)
        || (HasBooks && !(HasContent || HasChapters)); // Series
}
