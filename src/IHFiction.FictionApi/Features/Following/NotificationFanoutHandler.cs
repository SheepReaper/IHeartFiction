#pragma warning disable CA1515 // Wolverine IncludeType requires public handler/message types.

using System.Text.Json;

using IHFiction.Data.Contexts;
using IHFiction.Data.Notifications.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.SharedKernel.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using WebPush;

namespace IHFiction.FictionApi.Features.Following;

// Preserve the durable message identity across folder/namespace changes.
[Wolverine.Attributes.MessageIdentity("IHFiction.FictionApi.Notifications.StoryPublishedNotificationRequested")]
public sealed record StoryPublishedNotificationRequested(Ulid StoryId);
// Preserve the durable message identity across folder/namespace changes.
[Wolverine.Attributes.MessageIdentity("IHFiction.FictionApi.Notifications.StoryCompletedNotificationRequested")]
public sealed record StoryCompletedNotificationRequested(Ulid StoryId);
// Preserve the durable message identity across folder/namespace changes.
[Wolverine.Attributes.MessageIdentity("IHFiction.FictionApi.Notifications.ChapterPublishedNotificationRequested")]
public sealed record ChapterPublishedNotificationRequested(Ulid ChapterId);

public sealed partial class NotificationFanoutHandler(
    FictionDbContext context,
    IOptions<WebPushOptions> webPushOptions,
    ILogger<NotificationFanoutHandler> logger)
{
    [LoggerMessage(
        EventId = 1000,
        Level = LogLevel.Warning,
        Message = "WebPush VAPID configuration is incomplete. Skipping push sends for notification {NotificationId} (testing-only log).")]
    private partial void LogMissingVapidConfiguration(Ulid notificationId);

    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Warning,
        Message = "WebPush subscription is gone and was removed for device {DeviceId} (testing-only log).")]
    private partial void LogRemovedGoneSubscription(Exception exception, string deviceId);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Warning,
        Message = "WebPush send failed for device {DeviceId} and endpoint {Endpoint} (testing-only log).")]
    private partial void LogPushSendFailed(Exception exception, string deviceId, string endpoint);

    public async Task Handle(
        StoryPublishedNotificationRequested message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        Story? story = await context.Stories
            .Include(candidate => candidate.Owner)
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == message.StoryId && candidate.PublishedAt != null, cancellationToken);

        if (story is null)
        {
            return;
        }

        NotificationRecord? notification = await context.Notifications
            .FirstOrDefaultAsync(candidate => candidate.NotificationKey == BuildStoryNotificationKey(story.Id), cancellationToken);

        if (notification is null)
        {
            notification = new NotificationRecord
            {
                NotificationKey = BuildStoryNotificationKey(story.Id),
                Kind = NotificationKinds.StoryPublished,
                Title = Truncate($"{story.Owner.Name} published a new story", 200),
                Body = Truncate($"{story.Title} is now live.", 500),
                TargetPath = $"/stories/{story.Id}",
                EventOccurredAt = story.PublishedAt!.Value,
                AuthorId = story.OwnerId,
                StoryId = story.Id
            };

            context.Notifications.Add(notification);
        }

        List<Ulid> userIds = await context.UserAuthorFollows
            .Where(follow => follow.AuthorId == story.OwnerId && follow.UserId != story.OwnerId)
            .Select(follow => follow.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<string> deviceIds = await context.DeviceAuthorFollows
            .Where(follow => follow.AuthorId == story.OwnerId)
            .Select(follow => follow.DeviceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        await AddMissingUserDeliveriesAsync(notification.Id, userIds, notification.EventOccurredAt, cancellationToken);
        await AddMissingDeviceDeliveriesAsync(notification.Id, deviceIds, notification.EventOccurredAt, cancellationToken);
        await SendDevicePushNotificationsAsync(deviceIds, notification, cancellationToken);

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task Handle(
        StoryCompletedNotificationRequested message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        Story? story = await context.Stories
            .Include(candidate => candidate.Owner)
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == message.StoryId
                    && candidate.PublishedAt != null
                    && candidate.CompletionStatus == StoryCompletionStatus.Complete,
                cancellationToken);

        if (story is null)
        {
            return;
        }

        NotificationRecord? notification = await context.Notifications
            .FirstOrDefaultAsync(candidate => candidate.NotificationKey == BuildStoryCompletedNotificationKey(story.Id), cancellationToken);

        if (notification is null)
        {
            notification = new NotificationRecord
            {
                NotificationKey = BuildStoryCompletedNotificationKey(story.Id),
                Kind = NotificationKinds.StoryCompleted,
                Title = Truncate($"{story.Title} is complete", 200),
                Body = Truncate($"{story.Owner.Name} marked {story.Title} as complete.", 500),
                TargetPath = $"/stories/{story.Id}",
                EventOccurredAt = story.UpdatedAt,
                AuthorId = story.OwnerId,
                StoryId = story.Id
            };

            context.Notifications.Add(notification);
        }

        List<Ulid> userIds = await context.UserStoryFollows
            .Where(follow => follow.StoryId == story.Id && follow.UserId != story.OwnerId)
            .Select(follow => follow.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<string> deviceIds = await context.DeviceStoryFollows
            .Where(follow => follow.StoryId == story.Id)
            .Select(follow => follow.DeviceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        await AddMissingUserDeliveriesAsync(notification.Id, userIds, notification.EventOccurredAt, cancellationToken);
        await AddMissingDeviceDeliveriesAsync(notification.Id, deviceIds, notification.EventOccurredAt, cancellationToken);
        await SendDevicePushNotificationsAsync(deviceIds, notification, cancellationToken);

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task Handle(
        ChapterPublishedNotificationRequested message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        Chapter? chapter = await context.Chapters
            .Include(candidate => candidate.Owner)
            .Include(candidate => candidate.Story)
            .Include(candidate => candidate.Book)
                .ThenInclude(book => book!.Story)
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == message.ChapterId && candidate.PublishedAt != null, cancellationToken);

        if (chapter is null)
        {
            return;
        }

        Ulid? storyId = chapter.StoryId ?? chapter.Book?.StoryId;
        string? storyTitle = chapter.Story?.Title ?? chapter.Book?.Story.Title;

        if (storyId is null || string.IsNullOrWhiteSpace(storyTitle))
        {
            return;
        }

        NotificationRecord? notification = await context.Notifications
            .FirstOrDefaultAsync(candidate => candidate.NotificationKey == BuildChapterNotificationKey(chapter.Id), cancellationToken);

        if (notification is null)
        {
            notification = new NotificationRecord
            {
                NotificationKey = BuildChapterNotificationKey(chapter.Id),
                Kind = NotificationKinds.ChapterPublished,
                Title = Truncate($"New chapter in {storyTitle}", 200),
                Body = Truncate($"{chapter.Title} by {chapter.Owner.Name} is now live.", 500),
                TargetPath = $"/read/{chapter.Id}",
                EventOccurredAt = chapter.PublishedAt!.Value,
                AuthorId = chapter.OwnerId,
                StoryId = storyId,
                ChapterId = chapter.Id
            };

            context.Notifications.Add(notification);
        }

        List<Ulid> authorFollowerUserIds = await context.UserAuthorFollows
            .Where(follow => follow.AuthorId == chapter.OwnerId && follow.UserId != chapter.OwnerId)
            .Select(follow => follow.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<Ulid> storyFollowerUserIds = await context.UserStoryFollows
            .Where(follow => follow.StoryId == storyId.Value && follow.UserId != chapter.OwnerId)
            .Select(follow => follow.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<string> authorFollowerDeviceIds = await context.DeviceAuthorFollows
            .Where(follow => follow.AuthorId == chapter.OwnerId)
            .Select(follow => follow.DeviceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<string> storyFollowerDeviceIds = await context.DeviceStoryFollows
            .Where(follow => follow.StoryId == storyId.Value)
            .Select(follow => follow.DeviceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        string[] combinedDeviceIds = [.. authorFollowerDeviceIds
            .Concat(storyFollowerDeviceIds)
            .Distinct(StringComparer.Ordinal)];

        await AddMissingUserDeliveriesAsync(
            notification.Id,
            authorFollowerUserIds.Concat(storyFollowerUserIds).Distinct(),
            notification.EventOccurredAt,
            cancellationToken);

        await AddMissingDeviceDeliveriesAsync(
            notification.Id,
            combinedDeviceIds,
            notification.EventOccurredAt,
            cancellationToken);

        await SendDevicePushNotificationsAsync(combinedDeviceIds, notification, cancellationToken);

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SendDevicePushNotificationsAsync(
        IEnumerable<string> deviceIds,
        NotificationRecord notification,
        CancellationToken cancellationToken)
    {
        string[] recipientIds = [.. deviceIds
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate))
            .Distinct(StringComparer.Ordinal)];

        if (recipientIds.Length == 0)
        {
            return;
        }

        WebPushOptions options = webPushOptions.Value;

        if (string.IsNullOrWhiteSpace(options.Subject)
            || string.IsNullOrWhiteSpace(options.PublicKey)
            || string.IsNullOrWhiteSpace(options.PrivateKey))
        {
            LogMissingVapidConfiguration(notification.Id);
            return;
        }

        List<DevicePushSubscription> subscriptions = await context.DevicePushSubscriptions
            .Where(subscription => recipientIds.Contains(subscription.DeviceId))
            .ToListAsync(cancellationToken);

        if (subscriptions.Count == 0)
        {
            return;
        }

        string payload = JsonSerializer.Serialize(new
        {
            title = notification.Title,
            body = notification.Body,
            url = notification.TargetPath
        });

        VapidDetails vapidDetails = new(options.Subject, options.PublicKey, options.PrivateKey);
        using WebPushClient webPushClient = new();
        DateTime deliveryAttemptedAt = DateTime.UtcNow;

        foreach (DevicePushSubscription? subscription in subscriptions)
        {
            PushSubscription pushSubscription = new(
                subscription.Endpoint,
                subscription.P256dhKey,
                subscription.AuthKey);

            try
            {
                await webPushClient.SendNotificationAsync(pushSubscription, payload, vapidDetails, cancellationToken);
                subscription.LastSuccessfulDeliveryAt = deliveryAttemptedAt;
                subscription.LastFailureAt = null;
            }
            catch (WebPushException exception) when ((int)exception.StatusCode == 410)
            {
                subscription.LastFailureAt = deliveryAttemptedAt;
                context.DevicePushSubscriptions.Remove(subscription);

                LogRemovedGoneSubscription(exception, subscription.DeviceId);
            }
            catch (WebPushException exception)
            {
                subscription.LastFailureAt = deliveryAttemptedAt;

                LogPushSendFailed(exception, subscription.DeviceId, subscription.Endpoint);
            }
        }
    }

    private async Task AddMissingUserDeliveriesAsync(
        Ulid notificationId,
        IEnumerable<Ulid> userIds,
        DateTime deliveredAt,
        CancellationToken cancellationToken)
    {
        Ulid[] recipientIds = [.. userIds.Distinct()];

        if (recipientIds.Length == 0)
        {
            return;
        }

        List<Ulid> existingRecipientIds = await context.UserNotificationDeliveries
            .Where(delivery => delivery.NotificationId == notificationId && recipientIds.Contains(delivery.UserId))
            .Select(delivery => delivery.UserId)
            .ToListAsync(cancellationToken);

        foreach (Ulid userId in recipientIds.Except(existingRecipientIds))
        {
            context.UserNotificationDeliveries.Add(new UserNotificationDelivery
            {
                NotificationId = notificationId,
                UserId = userId,
                DeliveredAt = deliveredAt
            });
        }
    }

    private async Task AddMissingDeviceDeliveriesAsync(
        Ulid notificationId,
        IEnumerable<string> deviceIds,
        DateTime deliveredAt,
        CancellationToken cancellationToken)
    {
        string[] recipientIds = [.. deviceIds.Distinct(StringComparer.Ordinal)];

        if (recipientIds.Length == 0)
        {
            return;
        }

        List<string> existingRecipientIds = await context.DeviceNotificationDeliveries
            .Where(delivery => delivery.NotificationId == notificationId && recipientIds.Contains(delivery.DeviceId))
            .Select(delivery => delivery.DeviceId)
            .ToListAsync(cancellationToken);

        foreach (string? deviceId in recipientIds.Except(existingRecipientIds, StringComparer.Ordinal))
        {
            context.DeviceNotificationDeliveries.Add(new DeviceNotificationDelivery
            {
                NotificationId = notificationId,
                DeviceId = deviceId,
                DeliveredAt = deliveredAt
            });
        }
    }

    private static string BuildStoryNotificationKey(Ulid storyId)
    {
        return $"{NotificationKinds.StoryPublished}:{storyId}";
    }

    private static string BuildStoryCompletedNotificationKey(Ulid storyId)
    {
        return $"{NotificationKinds.StoryCompleted}:{storyId}";
    }

    private static string BuildChapterNotificationKey(Ulid chapterId)
    {
        return $"{NotificationKinds.ChapterPublished}:{chapterId}";
    }


    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..(maxLength - 3)] + "...";
    }
}
#pragma warning restore CA1515
