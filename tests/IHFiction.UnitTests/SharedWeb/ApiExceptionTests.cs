using System.Net;
using System.Text;

using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.Administration;

namespace IHFiction.UnitTests.SharedWeb;

public sealed class ApiExceptionTests
{
    [Fact]
    public async Task RenameConflict_ThroughGeneratedClient_PreservesExplanation()
    {
        using ConflictHandler handler = new();
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://api.example/") };
        Result<RenameCanonicalTagResponse> result = await new AdminService(new FictionApiClient(http)).RenameCanonicalTagAsync(
            Ulid.NewUlid(), "genre", null, "Drama", "Inline rename", TestContext.Current.CancellationToken);
        Assert.False(result.IsSuccess);
        Assert.Equal("RenameCanonicalTag.Conflict", result.DomainError.Code);
        Assert.Equal("That tag spelling already belongs to another tag family.", result.DomainError.Description);
    }

    private sealed class ConflictHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent("{\"status\":409,\"domainError\":{\"code\":\"RenameCanonicalTag.Conflict\",\"description\":\"That tag spelling already belongs to another tag family.\"}}", Encoding.UTF8, "application/problem+json")
            });
        }

    }
    [Fact]
    public void Conflict_PreservesActionableDomainError()
    {
        ApiException exception = new("Conflict", 409,
            "{\"status\":409,\"domainError\":{\"code\":\"RenameCanonicalTag.Conflict\",\"description\":\"That tag spelling already belongs to another tag family.\"}}",
            new Dictionary<string, IEnumerable<string>>(), null);
        DomainError error = exception.ToDomainError();
        Assert.Equal("RenameCanonicalTag.Conflict", error.Code);
        Assert.Equal("That tag spelling already belongs to another tag family.", error.Description);
    }
}
