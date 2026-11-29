using FluentAssertions;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Notifications.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Features.Following;
using IHFiction.SharedKernel.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IHFiction.UnitTests.Features.Following;

public class StoryCompletedNotificationTests
{
    [Fact]
    public async Task Handle_CompletePublishedStory_DeliversOnceToStoryFollowers()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        User follower = User.FromUserId(Guid.NewGuid(), "Reader");
        Story story = new()

        {
            Id = Ulid.NewUlid(),
            Title = "Finished Story",
            Description = "A completed story for notification testing.",
            OwnerId = author.Id,
            PublishedAt = DateTime.UtcNow.AddDays(-1),
            CompletionStatus = StoryCompletionStatus.Complete
        };

        context.AddRange(author, follower, story);
        context.UserStoryFollows.Add(new UserStoryFollow { UserId = follower.Id, StoryId = story.Id });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        NotificationFanoutHandler handler = CreateHandler(context);
        StoryCompletedNotificationRequested message = new(story.Id);

        await handler.Handle(message, TestContext.Current.CancellationToken);
        await handler.Handle(message, TestContext.Current.CancellationToken);

        NotificationRecord notification = await context.Notifications.SingleAsync(TestContext.Current.CancellationToken);
        notification.Kind.Should().Be(NotificationKinds.StoryCompleted);
        notification.NotificationKey.Should().Be($"{NotificationKinds.StoryCompleted}:{story.Id}");
        (await context.UserNotificationDeliveries.ToListAsync(TestContext.Current.CancellationToken))
            .Should().ContainSingle(delivery => delivery.UserId == follower.Id && delivery.NotificationId == notification.Id);
    }

    [Fact]
    public async Task Handle_InProgressStory_DoesNotCreateNotification()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        Story story = new()

        {
            Id = Ulid.NewUlid(),
            Title = "Ongoing Story",
            Description = "An in-progress story for notification testing.",
            OwnerId = author.Id,
            PublishedAt = DateTime.UtcNow,
            CompletionStatus = StoryCompletionStatus.InProgress
        };

        context.AddRange(author, story);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await CreateHandler(context).Handle(
            new StoryCompletedNotificationRequested(story.Id),
            TestContext.Current.CancellationToken);

        (await context.Notifications.ToListAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    private static NotificationFanoutHandler CreateHandler(FictionDbContext context)
    {
        return new(
        context,
        Options.Create(new WebPushOptions { Subject = "", PublicKey = "", PrivateKey = "" }),
        NullLogger<NotificationFanoutHandler>.Instance);
    }


    private static FictionDbContext CreateContext()
    {
        DbContextOptions<FictionDbContext> options = new DbContextOptionsBuilder<FictionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new FictionDbContext(options);
    }
}
