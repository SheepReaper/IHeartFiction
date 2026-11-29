using IHFiction.Data.Contexts;
using IHFiction.Data.Notifications.Domain;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Features.Following;

internal static class DevicePushSubscriptionCleanup
{
    public static async Task RemoveIfDeviceHasNoFollowsAsync(
        FictionDbContext context,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        bool hasAuthorFollows = await context.DeviceAuthorFollows
            .AnyAsync(follow => follow.DeviceId == deviceId, cancellationToken);

        if (hasAuthorFollows)
        {
            return;
        }

        bool hasStoryFollows = await context.DeviceStoryFollows
            .AnyAsync(follow => follow.DeviceId == deviceId, cancellationToken);

        if (hasStoryFollows)
        {
            return;
        }

        List<DevicePushSubscription> subscriptions = await context.DevicePushSubscriptions
            .Where(subscription => subscription.DeviceId == deviceId)
            .ToListAsync(cancellationToken);

        if (subscriptions.Count is 0)
        {
            return;
        }

        context.DevicePushSubscriptions.RemoveRange(subscriptions);
        await context.SaveChangesAsync(cancellationToken);
    }
}
