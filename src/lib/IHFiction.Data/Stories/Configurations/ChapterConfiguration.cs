using IHFiction.Data.Stories.Domain;


using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class ChapterConfiguration : IEntityTypeConfiguration<Chapter>
{
    public void Configure(EntityTypeBuilder<Chapter> builder)
    {
        builder.Property(static chapter => chapter.StoryId)
            .HasColumnName("story_id");

        builder.Property(static chapter => chapter.BookId)
            .HasColumnName("book_id");

        builder.Property(static chapter => chapter.WorkBodyId)
            .HasColumnName("work_body_id")
            .IsRequired();
    }
}
