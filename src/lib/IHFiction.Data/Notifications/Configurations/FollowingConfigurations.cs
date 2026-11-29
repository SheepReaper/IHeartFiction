using IHFiction.Data.Notifications.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Notifications.Configurations;

internal sealed class UserAuthorFollowConfiguration : IEntityTypeConfiguration<UserAuthorFollow>
{
    public void Configure(EntityTypeBuilder<UserAuthorFollow> builder)
    {
        builder.ToTable("user_author_follows");

        builder.HasQueryFilter(static follow =>
            follow.User.DeletedAt == null &&
            follow.Author.DeletedAt == null);

        builder.Property(static follow => follow.UserId)
            .HasColumnName("user_id");

        builder.Property(static follow => follow.AuthorId)
            .HasColumnName("author_id");

        builder.HasIndex(static follow => new { follow.UserId, follow.AuthorId })
            .IsUnique();

        builder.HasOne(static follow => follow.User)
            .WithMany()
            .HasForeignKey(static follow => follow.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(static follow => follow.Author)
            .WithMany()
            .HasForeignKey(static follow => follow.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UserStoryFollowConfiguration : IEntityTypeConfiguration<UserStoryFollow>
{
    public void Configure(EntityTypeBuilder<UserStoryFollow> builder)
    {
        builder.ToTable("user_story_follows");

        builder.HasQueryFilter(static follow =>
            follow.User.DeletedAt == null &&
            follow.Story.DeletedAt == null);

        builder.Property(static follow => follow.UserId)
            .HasColumnName("user_id");

        builder.Property(static follow => follow.StoryId)
            .HasColumnName("story_id");

        builder.HasIndex(static follow => new { follow.UserId, follow.StoryId })
            .IsUnique();

        builder.HasOne(static follow => follow.User)
            .WithMany()
            .HasForeignKey(static follow => follow.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(static follow => follow.Story)
            .WithMany()
            .HasForeignKey(static follow => follow.StoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeviceAuthorFollowConfiguration : IEntityTypeConfiguration<DeviceAuthorFollow>
{
    public void Configure(EntityTypeBuilder<DeviceAuthorFollow> builder)
    {
        builder.ToTable("device_author_follows");

        builder.HasQueryFilter(static follow =>
            follow.Author.DeletedAt == null);

        builder.Property(static follow => follow.DeviceId)
            .HasColumnName("device_id")
            .HasMaxLength(100);

        builder.Property(static follow => follow.AuthorId)
            .HasColumnName("author_id");

        builder.HasIndex(static follow => new { follow.DeviceId, follow.AuthorId })
            .IsUnique();

        builder.HasOne(static follow => follow.Author)
            .WithMany()
            .HasForeignKey(static follow => follow.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeviceStoryFollowConfiguration : IEntityTypeConfiguration<DeviceStoryFollow>
{
    public void Configure(EntityTypeBuilder<DeviceStoryFollow> builder)
    {
        builder.ToTable("device_story_follows");

        builder.HasQueryFilter(static follow =>
            follow.Story.DeletedAt == null);

        builder.Property(static follow => follow.DeviceId)
            .HasColumnName("device_id")
            .HasMaxLength(100);

        builder.Property(static follow => follow.StoryId)
            .HasColumnName("story_id");

        builder.HasIndex(static follow => new { follow.DeviceId, follow.StoryId })
            .IsUnique();

        builder.HasOne(static follow => follow.Story)
            .WithMany()
            .HasForeignKey(static follow => follow.StoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}