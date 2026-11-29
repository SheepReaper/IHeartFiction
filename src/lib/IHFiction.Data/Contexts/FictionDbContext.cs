using IHFiction.Data.AgentAuth.Domain;
using IHFiction.Data.Authors.Domain;
using IHFiction.Data.BrowserReports.Domain;
using IHFiction.Data.Infrastructure;
using IHFiction.Data.Notifications.Domain;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using MongoDB.Bson;
using MongoDB.EntityFrameworkCore.Storage.ValueConversion;

using Wolverine.EntityFrameworkCore;

namespace IHFiction.Data.Contexts;

public class FictionDbContext(DbContextOptions options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<AgentIdentityLink> AgentIdentityLinks { get; set; } = null!;
    public DbSet<AgentRegistration> AgentRegistrations { get; set; } = null!;
    public DbSet<AgentAccessToken> AgentAccessTokens { get; set; } = null!;
    public DbSet<AgentAssertionReplay> AgentAssertionReplays { get; set; } = null!;
    public DbSet<User> Users { get; set; } = null!;
    public DbSet<Author> Authors { get; set; } = null!;
    public DbSet<Story> Stories { get; set; } = null!;
    public DbSet<StoryCover> StoryCovers { get; set; } = null!;
    public DbSet<Book> Books { get; set; } = null!;
    public DbSet<Chapter> Chapters { get; set; } = null!;
    public DbSet<Tag> Tags { get; set; } = null!;
    public DbSet<Anthology> Anthologies { get; set; } = null!;
    public DbSet<Work> Works { get; set; } = null!;
    public DbSet<WorkRead> WorkReads { get; set; } = null!;
    public DbSet<UserAuthorFollow> UserAuthorFollows { get; set; } = null!;
    public DbSet<UserStoryFollow> UserStoryFollows { get; set; } = null!;
    public DbSet<DeviceAuthorFollow> DeviceAuthorFollows { get; set; } = null!;
    public DbSet<DeviceStoryFollow> DeviceStoryFollows { get; set; } = null!;
    public DbSet<NotificationRecord> Notifications { get; set; } = null!;
    public DbSet<UserNotificationDelivery> UserNotificationDeliveries { get; set; } = null!;
    public DbSet<DeviceNotificationDelivery> DeviceNotificationDeliveries { get; set; } = null!;
    public DbSet<UserPushSubscription> UserPushSubscriptions { get; set; } = null!;
    public DbSet<DevicePushSubscription> DevicePushSubscriptions { get; set; } = null!;
    public DbSet<CspViolationReportRecord> CspViolationReports { get; set; } = null!;
    public DbSet<BrowserReportPayloadRecord> BrowserReportPayloads { get; set; } = null!;

    // apply configurations from assembly except for WorkBodyConfiguration
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema(Schemas.Application)
            .ApplyConfigurationsFromAssembly(typeof(FictionDbContext).Assembly,
                static config => !config.IsAssignableTo(typeof(IEntityTypeConfiguration<WorkBody>)));

        // Keep Wolverine's durable inbox/outbox schema under the same EF migration
        // lifecycle as the rest of the relational model.
        modelBuilder.MapWolverineEnvelopeStorage(Schemas.Wolverine);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        configurationBuilder
            .Properties<Ulid>()
            .HaveConversion<UlidToStringConverter>();

        configurationBuilder
            .Properties<ObjectId>()
            .HaveConversion<ObjectIdToStringConverter>();
    }
}
