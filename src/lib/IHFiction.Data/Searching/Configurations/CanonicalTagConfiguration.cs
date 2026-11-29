using IHFiction.Data.Searching.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Searching.Configurations;

internal sealed class CanonicalTagConfiguration : IEntityTypeConfiguration<CanonicalTag>
{
    public void Configure(EntityTypeBuilder<CanonicalTag> builder)
    {
        builder.HasMany(static tag => tag.Synonyms)
            .WithOne(static synonym => synonym.CanonicalTag)
            .HasForeignKey(static tag => tag.CanonicalTagId);
    }
}
