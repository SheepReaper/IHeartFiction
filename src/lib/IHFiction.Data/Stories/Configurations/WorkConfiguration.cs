using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Stories.Configurations;

internal sealed class WorkConfiguration : IEntityTypeConfiguration<Work>
{
    public void Configure(EntityTypeBuilder<Work> builder)
    {
        // Configure Table Per Hierarchy (TPH) inheritance
        // builder.HasDiscriminator<string>("discriminator")
        //     .HasValue<Story>("Story")
        //     .HasValue<Book>("Book")
        //     .HasValue<Anthology>("Anthology")
        //     .HasValue<Chapter>("Chapter");

        builder.HasQueryFilter(static work => !work.DeletedAt.HasValue);

        builder.HasMany(static work => work.Authors)
            .WithMany(static author => author.Works);

        builder.HasOne(static work => work.Owner)
            .WithMany(static author => author.OwnedWorks)
            .HasForeignKey(static work => work.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(static work => work.Title);
        builder.Property(static work => work.ReadCount).HasDefaultValue(0);
    }
}
