using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class StoryCoverConfiguration : IEntityTypeConfiguration<StoryCover>
{
    public void Configure(EntityTypeBuilder<StoryCover> builder)
    {
        builder.HasQueryFilter(static cover =>
            cover.Story.DeletedAt == null);

        builder.Property(static cover => cover.StoryId)
            .HasColumnName("story_id")
            .IsRequired();

        builder.Property(static cover => cover.OriginalFileName)
            .HasColumnName("original_file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(static cover => cover.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(static cover => cover.FileSizeBytes)
            .HasColumnName("file_size_bytes")
            .IsRequired();

        builder.Property(static cover => cover.ContentHash)
            .HasColumnName("content_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(static cover => cover.Content)
            .HasColumnName("content")
            .IsRequired();

        builder.HasIndex(static cover => cover.StoryId)
            .IsUnique();
    }
}