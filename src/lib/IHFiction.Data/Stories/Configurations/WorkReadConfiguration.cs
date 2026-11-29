using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class WorkReadConfiguration : IEntityTypeConfiguration<WorkRead>
{
    public void Configure(EntityTypeBuilder<WorkRead> builder)
    {
        builder.ToTable("work_reads");
        builder.HasQueryFilter(static read => !read.Work.DeletedAt.HasValue);
        builder.Property(static read => read.ReaderKey).HasMaxLength(66).IsRequired();
        builder.Property(static read => read.FirstReadAt).IsRequired();
        builder.Property(static read => read.LastReadAt).IsRequired();
        builder.HasIndex(static read => new { read.WorkId, read.ReaderKey }).IsUnique();
        builder.HasIndex(static read => new { read.ReaderKey, read.LastReadAt });
        builder.HasOne(static read => read.Work)
            .WithMany()
            .HasForeignKey(static read => read.WorkId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
