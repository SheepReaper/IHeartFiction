using IHFiction.Data.Searching.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Searching.Configurations;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.Property(static tag => tag.Category)
            .HasColumnName("category")
            .IsRequired();

        builder.Property(static tag => tag.Subcategory)
            .HasColumnName("subcategory");

        builder.Property(static tag => tag.Value)
            .HasColumnName("value")
            .IsRequired();

        builder.Property(static tag => tag.NormalizedKey)
            .HasColumnName("normalized_key")
            .HasMaxLength(152)
            .IsRequired();

        builder.HasIndex(static tag => tag.NormalizedKey)
            .IsUnique()
            .HasFilter("\"discriminator\" = 'CanonicalTag'");

        builder.HasMany(static tag => tag.Works)
            .WithMany(static work => work.Tags);
    }
}
