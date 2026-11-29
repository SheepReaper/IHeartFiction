using IHFiction.Data.Authors.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Authors.Configurations;

internal sealed class AuthorConfiguration : IEntityTypeConfiguration<Author>
{
    public void Configure(EntityTypeBuilder<Author> builder)
    {
        builder.OwnsOne(static author => author.Profile, static profileBuilder =>
        {
            profileBuilder.Property(static profile => profile.Bio)
                .HasColumnName("profile_bio");

            profileBuilder.OwnsMany(static profile => profile.SocialLinks, static socialLinkBuilder =>
            {
                socialLinkBuilder.ToTable("author_social_links");

                socialLinkBuilder.WithOwner().HasForeignKey("author_id");

                socialLinkBuilder.Property<Ulid>("author_id");

                socialLinkBuilder.Property(static link => link.Type)
                    .HasColumnName("type")
                    .HasMaxLength(50)
                    .IsRequired();

                socialLinkBuilder.Property(static link => link.Value)
                    .HasColumnName("value")
                    .HasMaxLength(500)
                    .IsRequired();

                socialLinkBuilder.HasKey("author_id", nameof(SocialLink.Type));

                socialLinkBuilder.HasIndex("author_id", nameof(SocialLink.Type))
                    .IsUnique();
            });
        });
    }
}
