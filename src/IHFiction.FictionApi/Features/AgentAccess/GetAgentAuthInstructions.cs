using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.AgentAuth;

using Microsoft.Extensions.Options;

namespace IHFiction.FictionApi.Features.AgentAccess;

internal static class GetAgentAuthInstructions
{
    private const string AuthMdPattern = "/auth.md";
    private const string MarkdownContentType = "text/markdown; charset=utf-8";
    private const string DefaultOidcAuthority = "https://auth.iheartfiction.net/realms/fiction";

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => nameof(GetAgentAuthInstructions);

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            builder.MapMethods(AuthMdPattern, [HttpMethods.Head], static (HttpContext context) =>
            {
                context.Response.ContentType = MarkdownContentType;
                return Results.Ok();
            }).ExcludeFromDescription();

            return builder.MapGet(AuthMdPattern, static (
                IOptions<BaseUrlOptions> baseUrl,
                IOptions<AgentAuthOptions> agentOptions,
                IConfiguration configuration) =>
            {
                string resource = baseUrl.Value.BaseUrl?.ToString().TrimEnd('/') ?? "https://api.iheartfiction.net";
                string issuer = agentOptions.Value.Issuer?.ToString().TrimEnd('/') ?? resource;
                string authority = configuration["OidcAuthority"] ?? DefaultOidcAuthority;
                return Results.Text(AuthMdContent.Generate(resource, issuer, authority), MarkdownContentType);
            }).ExcludeFromDescription();
        }
    }
}
