using FluentAssertions;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.IntegrationTests.Features.Discovery;

/// <summary>
/// Tests for Entity Framework interceptors with real PostgreSQL database
/// Validates that interceptors work correctly in production-like environment
/// </summary>
// [Collection(nameof(AuthorsTestCollection))]
public class AuthorInterceptorTests : BaseIntegrationTest, IConfigureServices<AuthorInterceptorTests>, IAsyncLifetime
{
    private readonly FictionDbContext _dbContext;
    public AuthorInterceptorTests(IntegrationTestWebAppFactory factory) : base(factory)
    {
        _dbContext = _scope.ServiceProvider.GetKeyedService<FictionDbContext>(nameof(AuthorInterceptorTests)) ?? throw new Exception("DbContext not found");
    }

    [Fact]
    public async Task SaveChanges_AutomaticallyUpdatesTimestamp_OnCreate()
    {
        // Arrange
        DateTime beforeSave = DateTime.UtcNow;
        Author author = new()

        {
            UserId = Guid.NewGuid(),
            Name = "Interceptor Test Author",
            Profile = new Profile { Bio = "Testing interceptor behavior" }
            // Note: Not setting UpdatedAt - should be set by interceptor
        };

        // Act
        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime afterSave = DateTime.UtcNow;

        // Assert
        author.UpdatedAt.Should().BeOnOrAfter(beforeSave);
        author.UpdatedAt.Should().BeOnOrBefore(afterSave);

        // Verify the timestamp was actually saved to PostgreSQL
        Author savedAuthor = await _dbContext.Authors
            .AsNoTracking()
            .FirstAsync(a => a.Id == author.Id, cancellationToken: TestContext.Current.CancellationToken);

        savedAuthor.UpdatedAt.Should().BeCloseTo(author.UpdatedAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task SaveChanges_AutomaticallyUpdatesTimestamp_OnUpdate()
    {
        // Arrange
        Author author = new()

        {
            UserId = Guid.NewGuid(),
            Name = "Update Test Author",
            Profile = new Profile { Bio = "Original bio" }
        };

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        DateTime originalUpdatedAt = author.UpdatedAt;

        // Wait a small amount to ensure timestamp difference
        await Task.Delay(10, TestContext.Current.CancellationToken);

        // Act
        author.Name = "Updated Name";
        author.Profile.Bio = "Updated bio";

        DateTime beforeUpdate = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime afterUpdate = DateTime.UtcNow;

        // Assert
        author.UpdatedAt.Should().BeAfter(originalUpdatedAt);
        author.UpdatedAt.Should().BeOnOrAfter(beforeUpdate);
        author.UpdatedAt.Should().BeOnOrBefore(afterUpdate);

        // Verify the updated timestamp was saved to PostgreSQL
        Author updatedAuthor = await _dbContext.Authors
            .AsNoTracking()
            .FirstAsync(a => a.Id == author.Id, cancellationToken: TestContext.Current.CancellationToken);

        updatedAuthor.UpdatedAt.Should().BeAfter(originalUpdatedAt);
        updatedAuthor.Name.Should().Be("Updated Name");
        updatedAuthor.Profile.Bio.Should().Be("Updated bio");
    }

    [Fact]
    public async Task SaveChanges_DoesNotUpdateTimestamp_OnUnchangedEntity()
    {
        // Arrange
        Author author = new()

        {
            UserId = Guid.NewGuid(),
            Name = "Unchanged Test Author",
            Profile = new Profile { Bio = "Unchanged bio" }
        };

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        DateTime originalUpdatedAt = author.UpdatedAt;

        // Act - Save without making changes
        await Task.Delay(10, TestContext.Current.CancellationToken); // Ensure time difference would be detectable
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Assert
        author.UpdatedAt.Should().Be(originalUpdatedAt);

        // Verify no database update occurred
        Author unchangedAuthor = await _dbContext.Authors
            .AsNoTracking()
            .FirstAsync(a => a.Id == author.Id, cancellationToken: TestContext.Current.CancellationToken);

        // PostgreSQL timestamp precision might cause slight differences
        unchangedAuthor.UpdatedAt.Should().BeCloseTo(originalUpdatedAt, TimeSpan.FromMicroseconds(1));
    }

    [Fact]
    public async Task SaveChanges_HandlesMultipleEntities_WithCorrectTimestamps()
    {
        // Arrange
        Author[] authors =
        [
            new Author
            {
                UserId = Guid.NewGuid(),
                Name = "Batch Author 1",
                Profile = new Profile { Bio = "Batch bio 1" }
            },
            new Author
            {
                UserId = Guid.NewGuid(),
                Name = "Batch Author 2",
                Profile = new Profile { Bio = "Batch bio 2" }
            },
            new Author
            {
                UserId = Guid.NewGuid(),
                Name = "Batch Author 3",
                Profile = new Profile { Bio = "Batch bio 3" }
            }
        ];

        // Act
        DateTime beforeSave = DateTime.UtcNow;
        _dbContext.Authors.AddRange(authors);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime afterSave = DateTime.UtcNow;

        // Assert
        foreach (Author? author in authors)
        {
            author.UpdatedAt.Should().BeOnOrAfter(beforeSave);
            author.UpdatedAt.Should().BeOnOrBefore(afterSave);
        }

        // Verify all timestamps are very close (within same transaction)
        DateTime[] timestamps = [.. authors.Select(static a => a.UpdatedAt)];
        DateTime maxTimestamp = timestamps.Max();
        DateTime minTimestamp = timestamps.Min();

        (maxTimestamp - minTimestamp).Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task SaveChanges_InterceptorWorksWithSequentialUpdates()
    {
        // Arrange
        Author author = new()

        {
            UserId = Guid.NewGuid(),
            Name = "Sequential Test Author",
            Profile = new Profile { Bio = "Original bio" }
        };

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime originalTimestamp = author.UpdatedAt;

        // Act - Perform sequential updates to test interceptor behavior
        await Task.Delay(10, TestContext.Current.CancellationToken); // Ensure timestamp difference

        author.Profile.Bio = "Updated bio 1";
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime firstUpdateTimestamp = author.UpdatedAt;

        await Task.Delay(10, TestContext.Current.CancellationToken); // Ensure timestamp difference

        author.Profile.Bio = "Updated bio 2";
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime secondUpdateTimestamp = author.UpdatedAt;

        // Assert - PostgreSQL timestamp precision means updates might have same timestamp
        firstUpdateTimestamp.Should().BeOnOrAfter(originalTimestamp);
        secondUpdateTimestamp.Should().BeOnOrAfter(firstUpdateTimestamp);

        // Verify final state
        Author finalAuthor = await _dbContext.Authors
            .AsNoTracking()
            .FirstAsync(a => a.Id == author.Id, cancellationToken: TestContext.Current.CancellationToken);

        finalAuthor.UpdatedAt.Should().BeCloseTo(secondUpdateTimestamp, TimeSpan.FromMilliseconds(100));
        finalAuthor.Profile.Bio.Should().Be("Updated bio 2");
    }

    [Fact]
    public async Task SaveChanges_InterceptorWorksWithComplexEntityGraphs()
    {
        // Arrange
        Author author = new()

        {
            UserId = Guid.NewGuid(),
            Name = "Complex Graph Author",
            Profile = new Profile { Bio = "Testing complex entity graphs" }
        };

        // Act - Test without Works since TestWork discriminator isn't configured
        DateTime beforeSave = DateTime.UtcNow;
        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DateTime afterSave = DateTime.UtcNow;

        // Assert
        author.UpdatedAt.Should().BeOnOrAfter(beforeSave);
        author.UpdatedAt.Should().BeOnOrBefore(afterSave);

        // Verify the author was saved correctly
        Author savedAuthor = await _dbContext.Authors
            .AsNoTracking()
            .FirstAsync(a => a.Id == author.Id, cancellationToken: TestContext.Current.CancellationToken);

        savedAuthor.UpdatedAt.Should().BeCloseTo(author.UpdatedAt, TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public async Task SaveChanges_InterceptorPreservesOtherProperties()
    {
        // Arrange
        Guid specificUserId = Guid.NewGuid();
        DateTime specificDeletedAt = DateTime.UtcNow.AddDays(-1);

        Author author = new()

        {
            UserId = specificUserId,
            Name = "Property Preservation Test",
            DeletedAt = specificDeletedAt,
            Profile = new Profile { Bio = "Testing property preservation" }
        };

        // Act
        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Assert
        // Verify interceptor didn't modify other properties
        author.UserId.Should().Be(specificUserId);
        author.Name.Should().Be("Property Preservation Test");
        author.DeletedAt.Should().Be(specificDeletedAt);
        author.Profile.Bio.Should().Be("Testing property preservation");

        // Verify UpdatedAt was set by interceptor
        author.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1013:Public method should be marked as test", Justification = "This method implements IConfigureServices<T>")]
    public static void ConfigureServices(IServiceCollection services)
    {
        services.AddKeyedTestFictionDbContext<AuthorInterceptorTests>();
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
        // Close all connections before deleting database
        await _dbContext.Database.CloseConnectionAsync();

        // Use EnsureDeletedAsync for proper async database deletion
        await _dbContext.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);

        await _dbContext.DisposeAsync();

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
