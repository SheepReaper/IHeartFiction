using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.AgentAuth;

using Microsoft.Extensions.Options;

namespace IHFiction.FictionApi.Features.AgentAccess;

internal static class GetOAuthProtectedResourceMetadata
{
    private const string ProtectedResourcePattern = "/.well-known/oauth-protected-resource";

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => nameof(GetOAuthProtectedResourceMetadata);

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            builder.MapMethods(ProtectedResourcePattern, [HttpMethods.Head], static (HttpContext context, IOptions<BaseUrlOptions> options) =>
            {
                string resource = options.Value.BaseUrl?.ToString().TrimEnd('/') ?? string.Empty;
                context.Response.Headers.Link = $"<{resource}{ProtectedResourcePattern}>; rel=\"oauth-protected-resource\"";
                return Results.Ok();
            }).ExcludeFromDescription();

            return builder.MapGet(ProtectedResourcePattern, static (
                IOptions<BaseUrlOptions> baseUrl,
                IOptions<AgentAuthOptions> agentOptions,
                IConfiguration configuration) =>
            {
                string resource = baseUrl.Value.BaseUrl?.ToString().TrimEnd('/') ?? "https://api.iheartfiction.net";
                string agentIssuer = agentOptions.Value.Issuer?.ToString().TrimEnd('/') ?? resource;
                return Results.Json(new OAuthProtectedResourceMetadata(
                    Resource: resource,
                    AuthorizationServers: [agentIssuer],
                    ScopesSupported: ["agent.read", "profile.read"],
                    BearerMethodsSupported: ["header"],
                    ResourceDocumentation: $"{resource}/auth.md"));
            }).ExcludeFromDescription();
        }
    }
}
