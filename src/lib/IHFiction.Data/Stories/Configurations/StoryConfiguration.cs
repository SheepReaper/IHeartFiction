using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class StoryConfiguration : IEntityTypeConfiguration<Story>
{
    public void Configure(EntityTypeBuilder<Story> builder)
    {
        builder.Property(static story => story.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.Property(static story => story.CompletionStatus)
            .HasColumnName("completion_status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasOne(static story => story.Cover)
            .WithOne(static cover => cover.Story)
            .HasForeignKey<StoryCover>(static cover => cover.StoryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(static story => story.WorkBodyId)
            .HasColumnName("work_body_id");

        builder.HasMany(static story => story.Chapters)
            .WithOne(static chapter => chapter.Story)
            .HasForeignKey(static c => c.StoryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(static story => story.Books)
            .WithOne(static book => book.Story)
            .HasForeignKey(static b => b.StoryId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
