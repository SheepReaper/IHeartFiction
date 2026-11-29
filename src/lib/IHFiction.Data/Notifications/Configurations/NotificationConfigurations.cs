using IHFiction.Data.Notifications.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Notifications.Configurations;

internal sealed class NotificationRecordConfiguration : IEntityTypeConfiguration<NotificationRecord>
{
    public void Configure(EntityTypeBuilder<NotificationRecord> builder)
    {
        builder.ToTable("notifications");

        builder.HasQueryFilter(static notification =>
            notification.Author.DeletedAt == null);

        builder.Property(static notification => notification.NotificationKey)
            .HasColumnName("notification_key")
            .HasMaxLength(200);

        builder.Property(static notification => notification.Kind)
            .HasColumnName("kind")
            .HasMaxLength(50);

        builder.Property(static notification => notification.Title)
            .HasColumnName("title")
            .HasMaxLength(200);

        builder.Property(static notification => notification.Body)
            .HasColumnName("body")
            .HasMaxLength(500);

        builder.Property(static notification => notification.TargetPath)
            .HasColumnName("target_path")
            .HasMaxLength(500);

        builder.Property(static notification => notification.EventOccurredAt)
            .HasColumnName("event_occurred_at");

        builder.Property(static notification => notification.AuthorId)
            .HasColumnName("author_id");

        builder.Property(static notification => notification.StoryId)
            .HasColumnName("story_id");

        builder.Property(static notification => notification.ChapterId)
            .HasColumnName("chapter_id");

        builder.HasIndex(static notification => notification.NotificationKey)
            .IsUnique();

        builder.HasIndex(static notification => notification.AuthorId);
        builder.HasIndex(static notification => notification.StoryId);
        builder.HasIndex(static notification => notification.ChapterId);

        builder.HasOne(static notification => notification.Author)
            .WithMany()
            .HasForeignKey(static notification => notification.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(static notification => notification.Story)
            .WithMany()
            .HasForeignKey(static notification => notification.StoryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(static notification => notification.Chapter)
            .WithMany()
            .HasForeignKey(static notification => notification.ChapterId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class UserNotificationDeliveryConfiguration : IEntityTypeConfiguration<UserNotificationDelivery>
{
    public void Configure(EntityTypeBuilder<UserNotificationDelivery> builder)
    {
        builder.ToTable("user_notification_deliveries");

        builder.HasQueryFilter(static delivery =>
            delivery.User.DeletedAt == null);

        builder.Property(static delivery => delivery.NotificationId)
            .HasColumnName("notification_id");

        builder.Property(static delivery => delivery.UserId)
            .HasColumnName("user_id");

        builder.Property(static delivery => delivery.DeliveredAt)
            .HasColumnName("delivered_at");

        builder.Property(static delivery => delivery.ReadAt)
            .HasColumnName("read_at");

        builder.Ignore(static delivery => delivery.IsRead);

        builder.HasIndex(static delivery => new { delivery.UserId, delivery.NotificationId })
            .IsUnique();

        builder.HasOne(static delivery => delivery.Notification)
            .WithMany()
            .HasForeignKey(static delivery => delivery.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(static delivery => delivery.User)
            .WithMany()
            .HasForeignKey(static delivery => delivery.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeviceNotificationDeliveryConfiguration : IEntityTypeConfiguration<DeviceNotificationDelivery>
{
    public void Configure(EntityTypeBuilder<DeviceNotificationDelivery> builder)
    {
        builder.ToTable("device_notification_deliveries");

        builder.HasQueryFilter(static delivery =>
            delivery.Notification.Author.DeletedAt == null);

        builder.Property(static delivery => delivery.NotificationId)
            .HasColumnName("notification_id");

        builder.Property(static delivery => delivery.DeviceId)
            .HasColumnName("device_id")
            .HasMaxLength(100);

        builder.Property(static delivery => delivery.DeliveredAt)
            .HasColumnName("delivered_at");

        builder.Property(static delivery => delivery.ReadAt)
            .HasColumnName("read_at");

        builder.Ignore(static delivery => delivery.IsRead);

        builder.HasIndex(static delivery => new { delivery.DeviceId, delivery.NotificationId })
            .IsUnique();

        builder.HasOne(static delivery => delivery.Notification)
            .WithMany()
            .HasForeignKey(static delivery => delivery.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}