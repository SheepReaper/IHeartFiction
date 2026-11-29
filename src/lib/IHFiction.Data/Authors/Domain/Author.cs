using System.ComponentModel.DataAnnotations.Schema;

using IHFiction.Data.Stories.Domain;

namespace IHFiction.Data.Authors.Domain;

public sealed class Author : User
{
    public Profile Profile { get; set; } = new();

    public ICollection<Work> Works { get; } = [];

    public ICollection<Work> OwnedWorks { get; } = [];

    // Convenience property to get only stories from Works
    // Works must be loaded for this to work
    [NotMapped]
    public IEnumerable<Story> Stories => Works.OfType<Story>();

    public static Author FromUser(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return new()
        {
            Id = user.Id,
            UserId = user.UserId,
            Name = user.Name,
            GravatarEmail = user.GravatarEmail,
            UpdatedAt = user.UpdatedAt,
            DeletedAt = user.DeletedAt
        };
    }
}