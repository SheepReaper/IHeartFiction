using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb.Extensions;
using IHFiction.SharedWeb.Services;

namespace IHFiction.SharedWeb.Features.Following;

public sealed class NotificationService
{
    private readonly IFictionApiClient _client;
    private readonly Func<Task<string?>> _getOrCreateDeviceIdAsync;

    public NotificationService(IFictionApiClient client, DeviceIdentityService deviceIdentity)
    {
        ArgumentNullException.ThrowIfNull(deviceIdentity);
        _client = client;
        _getOrCreateDeviceIdAsync = deviceIdentity.GetOrCreateAsync;
    }

    public NotificationService(IFictionApiClient client, Func<Task<string?>> getOrCreateDeviceIdAsync)
    {
        _client = client;
        this._getOrCreateDeviceIdAsync = getOrCreateDeviceIdAsync;
    }

    public async Task<Result<FollowSnapshot>> GetFollowSnapshotAsync(bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        if (isAuthenticated)
        {
            Result<GetOwnFollowsResponse> ownResult = await _client.GetOwnFollowsAsync(null, cancellationToken).HandleApiException();
            string? authDeviceId = await GetOrCreateDeviceIdAsync();
            Result<GetDeviceFollowsResponse> authDeviceResult = await _client.GetDeviceFollowsAsync(authDeviceId, null, cancellationToken).HandleApiException();

            if (ownResult.IsFailure && authDeviceResult.IsFailure)
            {
                return ownResult.DomainError;
            }

            FollowSnapshot ownSnapshot = ownResult.IsFailure
                ? new FollowSnapshot([], [])
                : MapFollowSnapshot(ownResult.Value);

            FollowSnapshot deviceSnapshot = authDeviceResult.IsFailure
                ? new FollowSnapshot([], [])
                : MapFollowSnapshot(authDeviceResult.Value);

            return MergeFollowSnapshot(ownSnapshot, deviceSnapshot);
        }

        string? deviceId = await GetOrCreateDeviceIdAsync();
        Result<GetDeviceFollowsResponse> deviceResult = await _client.GetDeviceFollowsAsync(deviceId, null, cancellationToken).HandleApiException();
        return deviceResult.IsFailure
            ? deviceResult.DomainError
            : MapFollowSnapshot(deviceResult.Value);
    }

    public async Task<Result<NotificationInbox>> GetNotificationsAsync(bool isAuthenticated, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (isAuthenticated)
        {
            Result<GetOwnNotificationsResponse> ownResult = await _client.GetOwnNotificationsAsync(limit, null, cancellationToken).HandleApiException();
            string? authDeviceId = await GetOrCreateDeviceIdAsync();
            Result<GetDeviceNotificationsResponse> authDeviceResult = await _client.GetDeviceNotificationsAsync(authDeviceId, limit, null, cancellationToken).HandleApiException();

            if (ownResult.IsFailure && authDeviceResult.IsFailure)
            {
                return ownResult.DomainError;
            }

            NotificationInbox ownInbox = ownResult.IsFailure
                ? new NotificationInbox([], 0)
                : MapNotificationInbox(ownResult.Value);

            NotificationInbox deviceInbox = authDeviceResult.IsFailure
                ? new NotificationInbox([], 0)
                : MapNotificationInbox(authDeviceResult.Value);

            return MergeNotificationInbox(ownInbox, deviceInbox, limit);
        }

        string? deviceId = await GetOrCreateDeviceIdAsync();
        Result<GetDeviceNotificationsResponse> deviceResult = await _client.GetDeviceNotificationsAsync(deviceId, limit, null, cancellationToken).HandleApiException();
        return deviceResult.IsFailure
            ? deviceResult.DomainError
            : MapNotificationInbox(deviceResult.Value);
    }

    public async Task<Result> FollowAuthorAsync(Ulid authorId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        return isAuthenticated
            ? await _client.FollowAuthorAsync(authorId, null, cancellationToken).HandleApiException()
            : await _client.FollowAuthorForDeviceAsync(authorId, await GetOrCreateDeviceIdAsync(), null, cancellationToken).HandleApiException();
    }

    public async Task<Result> UnfollowAuthorAsync(Ulid authorId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        return isAuthenticated
            ? await _client.UnfollowAuthorAsync(authorId, null, cancellationToken).HandleApiException()
            : await _client.UnfollowAuthorForDeviceAsync(authorId, await GetOrCreateDeviceIdAsync(), null, cancellationToken).HandleApiException();
    }

    public async Task<Result> FollowStoryAsync(Ulid storyId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        return isAuthenticated
            ? await _client.FollowStoryAsync(storyId, null, cancellationToken).HandleApiException()
            : await _client.FollowStoryForDeviceAsync(storyId, await GetOrCreateDeviceIdAsync(), null, cancellationToken).HandleApiException();
    }

    public async Task<Result> UnfollowStoryAsync(Ulid storyId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        return isAuthenticated
            ? await _client.UnfollowStoryAsync(storyId, null, cancellationToken).HandleApiException()
            : await _client.UnfollowStoryForDeviceAsync(storyId, await GetOrCreateDeviceIdAsync(), null, cancellationToken).HandleApiException();
    }

    public async Task<Result> MarkNotificationReadAsync(Ulid notificationId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        if (!isAuthenticated)
        {
            return await _client.MarkDeviceNotificationReadAsync(notificationId, await GetOrCreateDeviceIdAsync(), null, cancellationToken).HandleApiException();
        }

        Result<LinkedOfMarkOwnNotificationReadResponse> ownResult = await _client.MarkOwnNotificationReadAsync(notificationId, null, cancellationToken).HandleApiException();
        if (ownResult.IsSuccess)
        {
            return ownResult;
        }

        string? deviceId = await GetOrCreateDeviceIdAsync();
        Result<MarkDeviceNotificationReadResponse> deviceResult = await _client.MarkDeviceNotificationReadAsync(notificationId, deviceId, null, cancellationToken).HandleApiException();

        return deviceResult.IsSuccess
            ? deviceResult
            : ownResult;
    }

    public async Task<Result> RegisterPushSubscriptionAsync(
        BrowserPushSubscription subscription,
        bool isAuthenticated,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return isAuthenticated
            ? await _client.RegisterOwnPushSubscriptionAsync(subscription, cancellationToken).HandleApiException()
            : await _client.RegisterDevicePushSubscriptionAsync(subscription, await GetOrCreateDeviceIdAsync(), cancellationToken).HandleApiException();
    }

    public async Task<Result<bool>> IsAuthorFollowedAsync(Ulid authorId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        Result<FollowSnapshot> followsResult = await GetFollowSnapshotAsync(isAuthenticated, cancellationToken);
        return followsResult.IsFailure ? (Result<bool>)followsResult.DomainError : (Result<bool>)followsResult.Value.Authors.Any(author => author.AuthorId == authorId);
    }

    public async Task<Result<bool>> IsStoryFollowedAsync(Ulid storyId, bool isAuthenticated, CancellationToken cancellationToken = default)
    {
        Result<FollowSnapshot> followsResult = await GetFollowSnapshotAsync(isAuthenticated, cancellationToken);
        return followsResult.IsFailure ? (Result<bool>)followsResult.DomainError : (Result<bool>)followsResult.Value.Stories.Any(story => story.StoryId == storyId);
    }

    private async Task<string?> GetOrCreateDeviceIdAsync()
    {
        return await _getOrCreateDeviceIdAsync();
    }

    private static FollowSnapshot MapFollowSnapshot(GetOwnFollowsResponse response)
    {
        return new(
            [.. response.Authors.Select(static author => new FollowedAuthor(ParseUlid(author.AuthorId), author.Name))],
            [.. response.Stories.Select(static story => new FollowedStory(ParseUlid(story.StoryId), story.Title, story.IsPublished))]);
    }

    private static FollowSnapshot MapFollowSnapshot(GetDeviceFollowsResponse response)
    {
        return new(
            [.. response.Authors.Select(static author => new FollowedAuthor(ParseUlid(author.AuthorId), author.Name))],
            [.. response.Stories.Select(static story => new FollowedStory(ParseUlid(story.StoryId), story.Title, story.IsPublished))]);
    }

    private static NotificationInbox MapNotificationInbox(GetOwnNotificationsResponse response)
    {
        return new(
            [.. response.Items.Select(static item => new NotificationListItem(
                ParseUlid(item.NotificationId),
                item.Kind,
                item.Title,
                item.Body,
                item.TargetPath,
                item.EventOccurredAt.UtcDateTime,
                item.DeliveredAt.UtcDateTime,
                item.ReadAt?.UtcDateTime,
                ParseUlid(item.AuthorId),
                item.AuthorName,
                item.StoryId,
                item.StoryTitle,
                item.ChapterId,
                item.ChapterTitle))],
            response.UnreadCount);
    }

    private static NotificationInbox MapNotificationInbox(GetDeviceNotificationsResponse response)
    {
        return new(
            [.. response.Items.Select(static item => new NotificationListItem(
                ParseUlid(item.NotificationId),
                item.Kind,
                item.Title,
                item.Body,
                item.TargetPath,
                item.EventOccurredAt.UtcDateTime,
                item.DeliveredAt.UtcDateTime,
                item.ReadAt?.UtcDateTime,
                ParseUlid(item.AuthorId),
                item.AuthorName,
                item.StoryId,
                item.StoryTitle,
                item.ChapterId,
                item.ChapterTitle))],
            response.UnreadCount);
    }


    private static FollowSnapshot MergeFollowSnapshot(FollowSnapshot own, FollowSnapshot device)
    {
        List<FollowedAuthor> authors = [.. own.Authors
            .Concat(device.Authors)
            .DistinctBy(static author => author.AuthorId)];

        List<FollowedStory> stories = [.. own.Stories
            .Concat(device.Stories)
            .DistinctBy(static story => story.StoryId)];

        return new FollowSnapshot(authors, stories);
    }

    private static NotificationInbox MergeNotificationInbox(NotificationInbox own, NotificationInbox device, int limit)
    {
        List<NotificationListItem> items = [.. own.Items
            .Concat(device.Items)
            .GroupBy(static item => item.NotificationId)
            .Select(static group =>
            {
                List<NotificationListItem> ordered = [.. group.OrderByDescending(static item => item.DeliveredAt)];

                return ordered.FirstOrDefault(static item => item.ReadAt is null) ?? ordered[0];
            })
            .OrderByDescending(static item => item.DeliveredAt)
            .Take(limit)];

        int unreadCount = items.Count(static item => item.ReadAt is null);
        return new NotificationInbox(items, unreadCount);
    }

    private static Ulid ParseUlid(Ulid? value)
    {
        return value ?? throw new InvalidOperationException("Expected notification payload to include a required identifier.");
    }

}

public sealed record FollowSnapshot(
    IReadOnlyList<FollowedAuthor> Authors,
    IReadOnlyList<FollowedStory> Stories);

public sealed record FollowedAuthor(Ulid AuthorId, string Name);

public sealed record FollowedStory(Ulid StoryId, string Title, bool IsPublished);

public sealed record NotificationInbox(
    IReadOnlyList<NotificationListItem> Items,
    int UnreadCount);

public sealed record NotificationListItem(
    Ulid NotificationId,
    string Kind,
    string Title,
    string Body,
    string TargetPath,
    DateTime EventOccurredAt,
    DateTime DeliveredAt,
    DateTime? ReadAt,
    Ulid AuthorId,
    string AuthorName,
    Ulid? StoryId,
    string? StoryTitle,
    Ulid? ChapterId,
    string? ChapterTitle);

public sealed record PushSubscriptionKeys(
    string P256DH,
    string Auth
);

public sealed record PushSubscription(
    string Endpoint,
    double? ExpirationTime,
    PushSubscriptionKeys? Keys);

public sealed record BrowserPushSubscription(
    PushSubscription Subscription,
    string? UserAgent)
{
    public static RegisterDevicePushSubscriptionBody ToRegisterDevicePushSubscriptionBody(BrowserPushSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return new()
        {
            Endpoint = subscription.Subscription.Endpoint,
            P256dhKey = subscription.Subscription.Keys?.P256DH,
            AuthKey = subscription.Subscription.Keys?.Auth,
            ExpiresAt = subscription.Subscription.ExpirationTime.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds((long)subscription.Subscription.ExpirationTime) : null,
            UserAgent = subscription.UserAgent
        };
    }

    public static implicit operator RegisterDevicePushSubscriptionBody(BrowserPushSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        return ToRegisterDevicePushSubscriptionBody(subscription);
    }

    public static RegisterOwnPushSubscriptionBody ToRegisterOwnPushSubscriptionBody(BrowserPushSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return new()
        {
            Endpoint = subscription.Subscription.Endpoint,
            P256dhKey = subscription.Subscription.Keys?.P256DH,
            AuthKey = subscription.Subscription.Keys?.Auth,
            ExpiresAt = subscription.Subscription.ExpirationTime.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds((long)subscription.Subscription.ExpirationTime) : null,
            UserAgent = subscription.UserAgent
        };
    }

    public static implicit operator RegisterOwnPushSubscriptionBody(BrowserPushSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        return ToRegisterOwnPushSubscriptionBody(subscription);
    }
}
