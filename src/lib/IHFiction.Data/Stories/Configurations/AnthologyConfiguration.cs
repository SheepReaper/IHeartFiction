using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class AnthologyConfiguration : IEntityTypeConfiguration<Anthology>
{
    public void Configure(EntityTypeBuilder<Anthology> builder)
    {
        builder.Property(static anthology => anthology.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.HasMany(static anthology => anthology.Stories)
            .WithMany(static story => story.Anthologies);
    }
}