using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.Property(static book => book.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.Property(static book => book.StoryId)
            .HasColumnName("story_id");

        builder.HasMany(static book => book.Chapters)
            .WithOne(static chapter => chapter.Book)
            .HasForeignKey(static c => c.BookId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
