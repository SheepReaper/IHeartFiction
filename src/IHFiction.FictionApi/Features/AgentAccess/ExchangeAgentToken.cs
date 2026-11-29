using IHFiction.FictionApi.Infrastructure;

using static IHFiction.FictionApi.Features.AgentAccess.AgentAuthProtocol;

namespace IHFiction.FictionApi.Features.AgentAccess;

internal static class ExchangeAgentToken
{
    internal sealed class Endpoint : IEndpoint
    {
        public string Name => nameof(ExchangeAgentToken);

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            RouteGroupBuilder routes = CreateEndpointGroup(builder);

            return routes.MapPost("/oauth2/token", static async (
                HttpRequest request,
                AgentRegistrationService registrations,
                CancellationToken cancellationToken) =>
            {
                IFormCollection form = await request.ReadFormAsync(cancellationToken);
                try
                {
                    (string accessToken, int expiresIn, string scope, string? identityAssertion, DateTime? assertionExpires) = await registrations.ExchangeAsync(
                        form["grant_type"].ToString(),
                        form["assertion"].ToString(),
                        form["claim_token"].ToString(),
                        form["resource"].ToString(),
                        cancellationToken);
                    return Results.Json(new
                    {
                        access_token = accessToken,
                        token_type = "Bearer",
                        expires_in = expiresIn,
                        scope,
                        identity_assertion = identityAssertion,
                        assertion_expires = assertionExpires,
                    });
                }
                catch (AgentProtocolException exception)
                {
                    return ProtocolError(exception.Error, exception.Message, exception.StatusCode);
                }
            }).DisableAntiforgery().ExcludeFromDescription();
        }
    }
}
