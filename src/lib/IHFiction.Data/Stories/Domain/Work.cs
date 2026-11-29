using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Searching.Domain;
using IHFiction.SharedKernel.Entities;

namespace IHFiction.Data.Stories.Domain;

public abstract class Work : DomainUlidEntityWithTimestamp, ISoftDeletable
{
    public string Title { get; set; } = default!;

    public DateTime? PublishedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public bool IsPublished => PublishedAt.HasValue;
    public int ReadCount { get; set; }

    public ICollection<Author> Authors { get; } = [];

    public ICollection<Tag> Tags { get; } = [];

    public Ulid OwnerId { get; set; }
    public Author Owner { get; set; } = default!;
}
