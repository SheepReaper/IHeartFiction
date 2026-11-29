using System.Net;
using System.Net.Mime;
using System.Text.Json.Serialization;

using IHFiction.ServiceDefaults;
using IHFiction.SharedKernel.AgentAuth;
using IHFiction.SharedKernel.AgentSkills;
using IHFiction.SharedKernel.AiCatalog;
using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Configuration;
using IHFiction.SharedWeb.Csp;
using IHFiction.SharedWeb.Extensions;
using IHFiction.WebClient.Components;
using IHFiction.WebClient.Features.AgentAccess;
using IHFiction.WebClient.Features.Discovery;
using IHFiction.WebClient.Features.Reading;
using IHFiction.WebClient.Infrastructure;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

using Sidio.Sitemap.Blazor;

namespace IHFiction.WebClient.Extensions;

internal static class MiddlewarePipelineExtensions
{
    private const string ApiCatalogPath = "/.well-known/api-catalog";
    private const string AiCatalogPath = "/.well-known/ai-catalog.json";
    private const string DidWebPath = "/.well-known/did.json";
    private const string OAuthAuthorizationServerPath = "/.well-known/oauth-authorization-server";
    private const string OpenIdConfigurationPath = "/.well-known/openid-configuration";
    private const string OAuthProtectedResourcePath = "/.well-known/oauth-protected-resource";
    private const string AuthMdPath = "/auth.md";
    private const string AgentSkillsIndexPath = "/.well-known/agent-skills/index.json";
    private const string AgentSkillsBasePath = "/.well-known/agent-skills";

    extension(WebApplication app)
    {
        public WebApplication UseWebClientPipeline(IConfiguration configuration)
        {
            app.UseTrustedProxyForwarding();

            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Error", createScopeForErrors: true);
                app.UseHsts();
            }
            app.UseCsp();
            // Production TLS termination and HTTP-to-HTTPS redirects belong to the reverse proxy.
            // Keep internal HTTP health probes and service traffic on their configured transport.
            if (!app.Environment.IsProduction())
            {
                app.UseHttpsRedirection();
            }

            app.UseRouting();
            app.UseWebSockets();
            app.UseRateLimiter();
            app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
            app.UseAuthentication();
            app.UseMiddleware<VisitorContextMiddleware>();
            app.UseMiddleware<TagCanonicalizationMiddleware>();
            app.UseMiddleware<ReaderRedirectMiddleware>();
            app.UseMiddleware<MarkdownResponseMiddleware>();
            app.UseMiddleware<HomepageLinkHeaderMiddleware>();

            app.Use(async (context, next) =>
            {
                if (context.Request.Path.Equals(
                    "/_content/IHFiction.SharedWeb/js/service-worker.js",
                    StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.Headers["Service-Worker-Allowed"] = "/";
                }

                await next();
            });

            app.UseRequestTimeouts();
            app.UseOutputCache();

            app.MapStaticAssets();

            // Redirects and static endpoints
            app.MapGet("/stories/{storyId:ulid}/read", (Ulid storyId) => Results.Redirect($"/read/{storyId}", permanent: true));
            app.MapGet("/stories/{storyId:ulid}/chapters/{chapterId:ulid}", (Ulid storyId, Ulid chapterId) => Results.Redirect($"/read/{chapterId}", permanent: true));

            app.MapGet("/stories/{id}/cover", async Task<IResult> (
                string id,
                FictionApiClient fictionApiClient,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                if (!Ulid.TryParse(id, out _))
                {
                    return TypedResults.NotFound();
                }


                if (fictionApiClient is not FictionApiClient client)
                {

                    return TypedResults.Problem("Invalid API client registration.", statusCode: StatusCodes.Status500InternalServerError);
                }


                using HttpResponseMessage response = await client.GetStoryCoverResponseAsync(id, cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {

                    return TypedResults.NotFound();
                }


                if (response.StatusCode == HttpStatusCode.Forbidden)
                {

                    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
                }


                if (!response.IsSuccessStatusCode)
                {

                    return TypedResults.StatusCode((int)response.StatusCode);
                }


                string contentType = response.Content.Headers.ContentType?.ToString() ?? MediaTypeNames.Application.Octet;

                if (response.Headers.ETag is { } etag)
                {
                    httpContext.Response.Headers.ETag = etag.ToString();
                }


                if (response.Headers.CacheControl is { } cacheControl)
                {
                    httpContext.Response.Headers.CacheControl = cacheControl.ToString();
                }


                if (response.Content.Headers.LastModified is { } lastModified)
                {
                    httpContext.Response.Headers.LastModified = lastModified.ToString("R");
                }


                byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                return TypedResults.File(content, contentType);
            });

            app.MapGroup("authentication")
                .MapLoginAndLogout(CookieAuthenticationDefaults.AuthenticationScheme, SecurityExtensions.KeycloakAuthenticationScheme);

            app.MapAuthShortcuts();

            app.MapCspReportingEndpoint();

            app.MapGet("/robots.txt", (IOptions<SiteUrlOptions> siteUrl, HttpContext ctx) =>
            {
                string baseUrl = siteUrl.Value.BaseUrl!.ToString().TrimEnd('/');
                ctx.Response.Headers.CacheControl = "public, max-age=21600, s-maxage=21600";
                string body = $"Sitemap: {baseUrl}/sitemap.xml\nAgentmap: {baseUrl}/.well-known/ai-catalog.json\n";
                return Results.Text(body, MediaTypeNames.Text.Plain);
            }).CacheOutput("Robots");

            app.MapMethods(ApiCatalogPath, [HttpMethods.Get, HttpMethods.Head], (IOptions<ApiUrlOptions> apiUrl) =>
                Results.Redirect(
                    new Uri(apiUrl.Value.BaseUrl!, ApiCatalogPath).ToString(),
                    permanent: true,
                    preserveMethod: true));

            app.MapMethods(AiCatalogPath, [HttpMethods.Get, HttpMethods.Head], (IOptions<SiteUrlOptions> siteUrl, IOptions<ApiUrlOptions> apiUrl) =>
                Results.Json(AiCatalog.CreateDocument(siteUrl.Value.BaseUrl, apiUrl.Value.BaseUrl), contentType: "application/json"));

            app.MapMethods(DidWebPath, [HttpMethods.Get, HttpMethods.Head], (IOptions<SiteUrlOptions> siteUrl, IOptions<ApiUrlOptions> apiUrl) =>
                Results.Json(AiCatalog.CreateDidDocument(siteUrl.Value.BaseUrl, apiUrl.Value.BaseUrl), contentType: "application/json"));

            app.MapMethods(OAuthAuthorizationServerPath, [HttpMethods.Get, HttpMethods.Head], () =>
                Results.Redirect(
                    BuildDiscoveryMetadataUri(configuration, OAuthAuthorizationServerPath),
                    permanent: true,
                    preserveMethod: true));

            app.MapMethods(OpenIdConfigurationPath, [HttpMethods.Get, HttpMethods.Head], () =>
                Results.Redirect(
                    BuildDiscoveryMetadataUri(configuration, OpenIdConfigurationPath),
                    permanent: true,
                    preserveMethod: true));

            app.MapMethods(OAuthProtectedResourcePath, [HttpMethods.Get, HttpMethods.Head], (IOptions<SiteUrlOptions> siteUrl) =>
                Results.Json(CreateProtectedResourceMetadata(siteUrl.Value.BaseUrl!, configuration)));

            app.MapMethods(AuthMdPath, [HttpMethods.Get, HttpMethods.Head], (IOptions<ApiUrlOptions> apiUrl) =>
                Results.Text(
                    CreateAuthMd(apiUrl.Value.BaseUrl!, configuration),
                    "text/markdown; charset=utf-8"));

            app.MapMethods(AgentSkillsIndexPath, [HttpMethods.Get, HttpMethods.Head], () =>
                Results.Json(AgentSkillsCatalog.CreateDiscoveryDocument(), contentType: "application/json"));

            app.MapMethods(
                $"{AgentSkillsBasePath}/{{skillName}}/SKILL.md",
                [HttpMethods.Get, HttpMethods.Head],
                (string skillName) => string.Equals(skillName, AgentSkillsCatalog.ReadContentSkillName, StringComparison.OrdinalIgnoreCase)
                        ? Results.Text(AgentSkillsCatalog.ReadContentSkillMarkdown, "text/markdown; charset=utf-8")
                        : Results.NotFound());

            app.UseSitemap();

            app.MapDefaultEndpoints();

            app.UseAuthorization();
            app.UseAntiforgery();

            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null) // This is set in the CSP above
                .AddAdditionalAssemblies(typeof(IHFiction.SharedWeb._Imports).Assembly);

            return app;
        }
    }


    internal static string BuildDiscoveryMetadataUri(IConfiguration configuration, string discoveryPath)
    {
        return $"{GetOidcAuthority(configuration)}{discoveryPath}";
    }

    internal static SiteOAuthProtectedResourceMetadata CreateProtectedResourceMetadata(
        Uri siteBaseUrl,
        IConfiguration configuration)
    {
        return new(
            siteBaseUrl.AbsoluteUri.TrimEnd('/'),
            [GetOidcAuthority(configuration)],
            ["openid", "profile", "fiction_api"]);
    }


    internal static string CreateAuthMd(Uri apiBaseUrl, IConfiguration configuration)
    {
        return AuthMdContent.Generate(
            apiBaseUrl.AbsoluteUri,
            apiBaseUrl.AbsoluteUri,
            GetOidcAuthority(configuration));
    }


    private static string GetOidcAuthority(IConfiguration configuration)
    {
        return (configuration["OidcAuthority"]
            ?? throw new InvalidOperationException("OidcAuthority configuration is required for identity discovery."))
        .TrimEnd('/');
    }


    internal sealed record SiteOAuthProtectedResourceMetadata(
        [property: JsonPropertyName("resource")] string Resource,
        [property: JsonPropertyName("authorization_servers")] IReadOnlyList<string> AuthorizationServers,
        [property: JsonPropertyName("scopes_supported")] IReadOnlyList<string> ScopesSupported);
}
