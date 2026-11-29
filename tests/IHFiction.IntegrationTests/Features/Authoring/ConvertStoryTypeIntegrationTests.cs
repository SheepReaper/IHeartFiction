using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Features.Authoring;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using MongoDB.Bson;
using MongoDB.Driver;

namespace IHFiction.IntegrationTests.Features.Authoring;

// [Collection(nameof(StoriesTestCollection))]
public sealed class ConvertStoryTypeIntegrationTests : BaseIntegrationTest, IConfigureServices<ConvertStoryTypeIntegrationTests>, IAsyncLifetime
{
    private readonly FictionDbContext _dbContext;
    private readonly IMongoCollection<WorkBody> _workBodies;
    private readonly EntityLoaderService _entityLoader;
    private readonly ConvertStoryType _useCase;
    private bool _disposed;

    public ConvertStoryTypeIntegrationTests(IntegrationTestWebAppFactory factory) : base(factory)
    {
        _dbContext = _scope.ServiceProvider.GetKeyedService<FictionDbContext>(nameof(ConvertStoryTypeIntegrationTests)) ?? throw new Exception("DbContext not found");
        _workBodies = _scope.ServiceProvider.GetKeyedService<IMongoCollection<WorkBody>>(nameof(ConvertStoryTypeIntegrationTests)) ?? throw new Exception("WorkBodies collection not found");

        _entityLoader = new EntityLoaderService(_dbContext);

        // Construct a test-local UserService + AuthorizationService to avoid DI validation that expects global app connection strings
        UserService userService = new(_dbContext);
        AuthorizationService authorization = new(_dbContext, userService);

        _useCase = new ConvertStoryType(_dbContext, _workBodies, _entityLoader, authorization);
    }

    [Fact]
    public async Task UpgradeOneShotToChaptered_PersistsRelationalAndStoryDbChanges()
    {
        // Arrange: create author and story with WorkBodyId and ensure StoryDb has the WorkBody
        Author author = new() { Name = "Integration Author", UserId = Guid.NewGuid() };

        ObjectId workBodyId = ObjectId.GenerateNewId();

        Story story = new()

        {
            Title = "Integration Test Story",
            Description = "Test",
            Owner = author,
            OwnerId = author.Id,
            WorkBodyId = workBodyId
        };

        _dbContext.Authors.Add(author);
        _dbContext.Stories.Add(story);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Add WorkBody into story DB
        await _workBodies.InsertOneAsync(new WorkBody { Id = workBodyId, Content = "Original content" }, cancellationToken: TestContext.Current.CancellationToken);

        // Build a ClaimsPrincipal for the author so authorization resolves
        ClaimsPrincipal claims = new(new System.Security.Claims.ClaimsIdentity(
        [
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, author.UserId.ToString())
        ]));

        ConvertStoryType.ConvertStoryTypeBody body = new(TargetType: StoryType.MultiChapter);

        // Act
        Result result = await _useCase.HandleAsync(story.Id, body, claims, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);

        // Reload from relational DB
        Story persistedStory = await _dbContext.Stories.Include(s => s.Chapters).FirstAsync(s => s.Id == story.Id, TestContext.Current.CancellationToken);

        Assert.Null(persistedStory.WorkBodyId);
        Assert.Single(persistedStory.Chapters);

        Chapter chapter = persistedStory.Chapters[0];
        Assert.Equal(workBodyId, chapter.WorkBodyId);

        // Verify story DB still contains the work body
        WorkBody wb = await _workBodies.Find(w => w.Id == workBodyId).FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(wb);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1013:Public method should be marked as test", Justification = "This method implements IConfigureServices<T>")]
    public static void ConfigureServices(IServiceCollection services)
    {
        services
            .AddKeyedTestFictionDbContext<ConvertStoryTypeIntegrationTests>(configurePendingModelWarning: false, useDefaultInterceptors: false)
            .AddKeyedTestWorkBodyCollection<ConvertStoryTypeIntegrationTests>();
    }

    public async ValueTask InitializeAsync()
    {
        if (_dbContext.Database.GetPendingMigrations().Any())
        {
            await _dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        if (_disposed)
        {
            return;
        }

        // Close connections and drop databases

        await _dbContext.Database.CloseConnectionAsync();
        await _dbContext.Database.EnsureDeletedAsync();
        await _workBodies.Database.Client.DropDatabaseAsync(_workBodies.Database.DatabaseNamespace.DatabaseName);

        await _dbContext.DisposeAsync();

        _disposed = true;

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
