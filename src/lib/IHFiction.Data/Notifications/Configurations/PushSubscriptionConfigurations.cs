using IHFiction.Data.Notifications.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.Notifications.Configurations;

internal sealed class UserPushSubscriptionConfiguration : IEntityTypeConfiguration<UserPushSubscription>
{
    public void Configure(EntityTypeBuilder<UserPushSubscription> builder)
    {
        builder.ToTable("user_push_subscriptions");

        builder.HasQueryFilter(static subscription =>
            subscription.User.DeletedAt == null);

        builder.Property(static subscription => subscription.UserId)
            .HasColumnName("user_id");

        builder.Property(static subscription => subscription.Endpoint)
            .HasColumnName("endpoint")
            .HasMaxLength(500);

        builder.Property(static subscription => subscription.P256dhKey)
            .HasColumnName("p256dh_key")
            .HasMaxLength(200);

        builder.Property(static subscription => subscription.AuthKey)
            .HasColumnName("auth_key")
            .HasMaxLength(200);

        builder.Property(static subscription => subscription.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(static subscription => subscription.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(500);

        builder.Property(static subscription => subscription.LastSuccessfulDeliveryAt)
            .HasColumnName("last_successful_delivery_at");

        builder.Property(static subscription => subscription.LastFailureAt)
            .HasColumnName("last_failure_at");

        builder.HasIndex(static subscription => subscription.Endpoint)
            .IsUnique();

        builder.HasIndex(static subscription => subscription.UserId);

        builder.HasOne(static subscription => subscription.User)
            .WithMany()
            .HasForeignKey(static subscription => subscription.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DevicePushSubscriptionConfiguration : IEntityTypeConfiguration<DevicePushSubscription>
{
    public void Configure(EntityTypeBuilder<DevicePushSubscription> builder)
    {
        builder.ToTable("device_push_subscriptions");

        builder.Property(static subscription => subscription.DeviceId)
            .HasColumnName("device_id")
            .HasMaxLength(100);

        builder.Property(static subscription => subscription.Endpoint)
            .HasColumnName("endpoint")
            .HasMaxLength(500);

        builder.Property(static subscription => subscription.P256dhKey)
            .HasColumnName("p256dh_key")
            .HasMaxLength(200);

        builder.Property(static subscription => subscription.AuthKey)
            .HasColumnName("auth_key")
            .HasMaxLength(200);

        builder.Property(static subscription => subscription.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(static subscription => subscription.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(500);

        builder.Property(static subscription => subscription.LastSuccessfulDeliveryAt)
            .HasColumnName("last_successful_delivery_at");

        builder.Property(static subscription => subscription.LastFailureAt)
            .HasColumnName("last_failure_at");

        builder.HasIndex(static subscription => subscription.Endpoint)
            .IsUnique();

        builder.HasIndex(static subscription => subscription.DeviceId);
    }
}