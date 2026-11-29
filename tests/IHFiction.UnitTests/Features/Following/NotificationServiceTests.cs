using FluentAssertions;

using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.Following;

using NSubstitute;

namespace IHFiction.UnitTests.Features.Following;

public class NotificationServiceTests
{
    private const string DeviceId = "device-123";

    [Fact]
    public async Task GetNotificationsAsync_WhenAuthenticated_MergesOwnAndDeviceItems()
    {
        Ulid sharedNotificationId = Ulid.NewUlid();
        Ulid ownOnlyNotificationId = Ulid.NewUlid();
        Ulid deviceOnlyNotificationId = Ulid.NewUlid();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        IFictionApiClient client = Substitute.For<IFictionApiClient>();
        client.GetOwnNotificationsAsync(Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GetOwnNotificationsResponse
            {
                UnreadCount = 1,
                Items =
                {
                    CreateOwnNotification(sharedNotificationId, now.AddMinutes(-10), now.AddMinutes(-5)),
                    CreateOwnNotification(ownOnlyNotificationId, now.AddMinutes(-30), null)
                }
            });

        client.GetDeviceNotificationsAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GetDeviceNotificationsResponse
            {
                UnreadCount = 2,
                Items =
                {
                    CreateDeviceNotification(sharedNotificationId, now.AddMinutes(-2), null),
                    CreateDeviceNotification(deviceOnlyNotificationId, now.AddMinutes(-1), null)
                }
            });

        NotificationService service = CreateService(client);

        Result<NotificationInbox> result = await service.GetNotificationsAsync(true, limit: 10, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        NotificationInbox inbox = result.Value!;
        inbox.Items.Should().HaveCount(3);
        inbox.Items.Select(item => item.NotificationId).Should().Contain([sharedNotificationId, ownOnlyNotificationId, deviceOnlyNotificationId]);
        inbox.Items.Should().BeInDescendingOrder(item => item.DeliveredAt);
        inbox.Items.Single(item => item.NotificationId == sharedNotificationId).ReadAt.Should().BeNull();
        inbox.UnreadCount.Should().Be(3);
        await client.Received(1).GetDeviceNotificationsAsync(DeviceId, 10, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetFollowSnapshotAsync_WhenAuthenticated_MergesOwnAndDeviceFollows()
    {
        Ulid sharedAuthorId = Ulid.NewUlid();
        Ulid ownStoryId = Ulid.NewUlid();
        Ulid deviceStoryId = Ulid.NewUlid();

        IFictionApiClient client = Substitute.For<IFictionApiClient>();
        client.GetOwnFollowsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GetOwnFollowsResponse
            {
                Authors =
                {
                    new OwnFollowedAuthorItem { AuthorId = sharedAuthorId, Name = "Own Author" }
                },
                Stories =
                {
                    new OwnFollowedStoryItem { StoryId = ownStoryId, Title = "Own Story", IsPublished = true }
                }
            });

        client.GetDeviceFollowsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GetDeviceFollowsResponse
            {
                Authors =
                {
                    new DeviceFollowedAuthorItem { AuthorId = sharedAuthorId, Name = "Device Author" }
                },
                Stories =
                {
                    new DeviceFollowedStoryItem { StoryId = deviceStoryId, Title = "Device Story", IsPublished = false }
                }
            });

        NotificationService service = CreateService(client);

        Result<FollowSnapshot> result = await service.GetFollowSnapshotAsync(true, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        FollowSnapshot snapshot = result.Value!;
        snapshot.Authors.Should().HaveCount(1);
        snapshot.Stories.Should().HaveCount(2);
        snapshot.Authors.Should().Contain(author => author.AuthorId == sharedAuthorId);
        snapshot.Stories.Should().Contain(story => story.StoryId == ownStoryId);
        snapshot.Stories.Should().Contain(story => story.StoryId == deviceStoryId);
    }

    [Fact]
    public async Task MarkNotificationReadAsync_WhenOwnMarkFails_FallsBackToDeviceMark()
    {
        Ulid notificationId = Ulid.NewUlid();
        IFictionApiClient client = Substitute.For<IFictionApiClient>();
        client.MarkOwnNotificationReadAsync(Arg.Any<Ulid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(static _ => Task.FromException<LinkedOfMarkOwnNotificationReadResponse>(CreateApiException(404, "not found")));

        client.MarkDeviceNotificationReadAsync(Arg.Any<Ulid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new MarkDeviceNotificationReadResponse());

        NotificationService service = CreateService(client);

        Result result = await service.MarkNotificationReadAsync(notificationId, true, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await client.Received(1).MarkOwnNotificationReadAsync(notificationId, null, Arg.Any<CancellationToken>());
        await client.Received(1).MarkDeviceNotificationReadAsync(notificationId, DeviceId, null, Arg.Any<CancellationToken>());
    }

    private static NotificationService CreateService(IFictionApiClient client)
    {
        return new(client, static () => Task.FromResult<string?>(DeviceId));
    }


    private static OwnNotificationItem CreateOwnNotification(Ulid id, DateTimeOffset deliveredAt, DateTimeOffset? readAt)
    {
        return new()
        {
            NotificationId = id,
            Kind = "story_published",
            Title = $"Own {id}",
            Body = "Body",
            TargetPath = "/stories/test",
            EventOccurredAt = deliveredAt,
            DeliveredAt = deliveredAt,
            ReadAt = readAt,
            AuthorId = Ulid.NewUlid(),
            AuthorName = "Author"
        };
    }


    private static DeviceNotificationItem CreateDeviceNotification(Ulid id, DateTimeOffset deliveredAt, DateTimeOffset? readAt)
    {
        return new()
        {
            NotificationId = id,
            Kind = "story_published",
            Title = $"Device {id}",
            Body = "Body",
            TargetPath = "/stories/test",
            EventOccurredAt = deliveredAt,
            DeliveredAt = deliveredAt,
            ReadAt = readAt,
            AuthorId = Ulid.NewUlid(),
            AuthorName = "Author"
        };
    }


    private static ApiException CreateApiException(int statusCode, string response)
    {
        return new("Request failed.", statusCode, response, new Dictionary<string, IEnumerable<string>>(), null);
    }
}
