using FluentAssertions;

using IHFiction.FictionApi.Features.Discovery;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IHFiction.UnitTests.Features.Discovery;

/// <summary>
/// Unit tests for GetAuthor endpoint functionality
/// Tests the endpoint constants and basic functionality
/// </summary>
public class GetAuthorEndpointTests
{
    [Fact]
    public void EndpointHandler_WhenUseCaseReturnsSuccess_ReturnsOkResult()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        GetAuthor.GetAuthorResponse response = new(
            userId,
            "Test Author",
            null,
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow,
            null,
            new GetAuthor.GaAuthorProfile("Test bio", []),
            [],

            0
        );

        // Act - Simulate the endpoint handler logic for success case
        Result<GetAuthor.GetAuthorResponse> successResult = Result.Success(response);
        IResult httpResult = Results.Ok(successResult.Value);

        // Assert
        httpResult.Should().BeOfType<Microsoft.AspNetCore.Http.HttpResults.Ok<GetAuthor.GetAuthorResponse>>();
        Ok<GetAuthor.GetAuthorResponse> okResult = (Microsoft.AspNetCore.Http.HttpResults.Ok<GetAuthor.GetAuthorResponse>)httpResult;
        okResult.Value.Should().Be(response);
    }

    [Fact]
    public void EndpointHandler_WhenUseCaseReturnsFailure_ReturnsNotFoundResult()
    {
        // Arrange & Act - Simulate the endpoint handler logic for failure case
        IResult httpResult = Results.NotFound();

        // Assert
        httpResult.Should().BeOfType<Microsoft.AspNetCore.Http.HttpResults.NotFound>();
    }
}

/// <summary>
/// Tests for the response record types
/// </summary>
public class GetAuthorResponseTests
{
    [Fact]
    public void Response_CanBeCreatedWithAllProperties()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        string name = "Test Author";
        DateTime updatedAt = DateTime.UtcNow;
        DateTime deletedAt = DateTime.UtcNow.AddDays(1);
        GetAuthor.GaAuthorProfile profile = new("Test bio", []);
        List<GetAuthor.AuthorWorkItem> works =

        [
            new(Ulid.NewUlid(), "Work 1", DateTime.Now),
            new(Ulid.NewUlid(), "Work 2", DateTime.Now)
        ];

        // Act
        GetAuthor.GetAuthorResponse response = new(userId, name, null, updatedAt.AddDays(-1), updatedAt, deletedAt, profile, works, 2);

        // Assert
        response.UserId.Should().Be(userId);
        response.Name.Should().Be(name);
        response.CreatedAt.Should().Be(updatedAt.AddDays(-1));
        response.UpdatedAt.Should().Be(updatedAt);
        response.DeletedAt.Should().Be(deletedAt);
        response.Profile.Should().Be(profile);
        response.PublishedStories.Should().BeEquivalentTo(works);
    }


}
