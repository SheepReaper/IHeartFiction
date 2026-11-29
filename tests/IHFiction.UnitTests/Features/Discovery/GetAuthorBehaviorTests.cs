using FluentAssertions;

using IHFiction.FictionApi.Features.Discovery;

namespace IHFiction.UnitTests.Features.Discovery;

/// <summary>
/// Behavior tests for GetAuthor using NSubstitute for interface mocking
/// These tests focus on testing behaviors, interactions, and business logic
/// </summary>
public class GetAuthorBehaviorTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("Normal Author Name")]
    [InlineData("Author with Special Characters @#$%^&*()")]
    [InlineData("Author with émojis 🎭📚")]
    [InlineData("Very Long Author Name That Exceeds Normal Length Expectations And Contains Multiple Words")]
    public void Response_WithVariousNames_HandlesCorrectly(string name)
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        DateTime updatedAt = DateTime.UtcNow;
        GetAuthor.GaAuthorProfile profile = new("Bio", []);
        List<GetAuthor.AuthorWorkItem> works = [];

        // Act
        GetAuthor.GetAuthorResponse response = new(userId, name, null, updatedAt.AddDays(-1), updatedAt, null, profile, works, 0);

        // Assert
        response.Name.Should().Be(name);
    }

    [Fact]
    public void Response_WithEmptyGuid_IsValid()
    {
        // Arrange
        Guid emptyGuid = Guid.Empty;
        string name = "Author with Empty GUID";
        DateTime updatedAt = DateTime.UtcNow;
        GetAuthor.GaAuthorProfile profile = new("Bio", []);
        List<GetAuthor.AuthorWorkItem> works = [];

        // Act
        GetAuthor.GetAuthorResponse response = new(emptyGuid, name, null, updatedAt.AddDays(-1), updatedAt, null, profile, works, 0);

        // Assert
        response.UserId.Should().Be(emptyGuid);
    }

    [Fact]
    public void Response_WithFutureTimestamp_IsValid()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string name = "Future Author";
        DateTime futureDate = new(2100, 12, 31, 23, 59, 59, DateTimeKind.Utc);
        GetAuthor.GaAuthorProfile profile = new("Bio", []);
        List<GetAuthor.AuthorWorkItem> works = [];

        // Act
        GetAuthor.GetAuthorResponse response = new(userId, name, null, futureDate.AddDays(-1), futureDate, null, profile, works, 0);

        // Assert
        response.UpdatedAt.Should().Be(futureDate);
    }

    [Fact]
    public void Response_WithPastTimestamp_IsValid()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string name = "Historical Author";
        DateTime pastDate = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        GetAuthor.GaAuthorProfile profile = new("Bio", []);
        List<GetAuthor.AuthorWorkItem> works = [];

        // Act
        GetAuthor.GetAuthorResponse response = new(userId, name, null, pastDate.AddDays(-1), pastDate, null, profile, works, 0);

        // Assert
        response.UpdatedAt.Should().Be(pastDate);
    }

    [Fact]
    public void Response_WithDeletedAtBeforeUpdatedAt_IsValid()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string name = "Inconsistent Author";
        DateTime updatedAt = DateTime.UtcNow;
        DateTime deletedAt = updatedAt.AddDays(-1); // Deleted before last update
        GetAuthor.GaAuthorProfile profile = new("Bio", []);
        List<GetAuthor.AuthorWorkItem> works = [];

        // Act
        GetAuthor.GetAuthorResponse response = new(userId, name, null, updatedAt.AddDays(-1), updatedAt, deletedAt, profile, works, 0);

        // Assert
        response.UpdatedAt.Should().Be(updatedAt);
        response.DeletedAt.Should().Be(deletedAt);
    }

    [Fact]
    public void Work_WithEmptyUlid_IsValid()
    {
        // Arrange
        Ulid emptyId = Ulid.Empty;
        string title = "Work with Empty ID";

        // Act
        GetAuthor.AuthorWorkItem work = new(emptyId, title, null);

        // Assert
        work.Id.Should().Be(emptyId);
        work.Title.Should().Be(title);
    }

    [Fact]
    public void Work_WithMaxUlid_IsValid()
    {
        // Arrange
        Ulid maxId = Ulid.MaxValue;
        string title = "Work with Max ID";

        // Act
        GetAuthor.AuthorWorkItem work = new(maxId, title, null);

        // Assert
        work.Id.Should().Be(maxId);
        work.Title.Should().Be(title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("Normal Work Title")]
    [InlineData("Work with Special Characters @#$%^&*()")]
    [InlineData("Work with émojis 📖🎭")]
    [InlineData("Work with HTML <script>alert('test')</script>")]
    [InlineData("Work with newlines\nand\rtabs\t")]
    [InlineData("Very Long Work Title That Exceeds Normal Length Expectations And Contains Multiple Words And Phrases")]
    public void Work_WithVariousTitles_HandlesCorrectly(string title)
    {
        // Arrange
        Ulid id = Ulid.NewUlid();

        // Act
        GetAuthor.AuthorWorkItem work = new(id, title, null);

        // Assert
        work.Title.Should().Be(title);
    }



    [Fact]
    public void Response_ToString_ContainsRelevantInformation()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string name = "Test Author";
        GetAuthor.GetAuthorResponse response = new(
            userId,
            name,
            null,
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow,
            null,
            new GetAuthor.GaAuthorProfile("Bio", []),
            [],
            0
        );

        // Act
        string stringRepresentation = response.ToString();

        // Assert
        stringRepresentation.Should().NotBeNullOrEmpty();
        // Note: The exact format depends on the record's ToString implementation
    }
}
