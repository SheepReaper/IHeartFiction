using IHFiction.FictionApi.Features.AgentAccess;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.ServiceDefaults;

using Scalar.AspNetCore;

namespace IHFiction.FictionApi.Extensions;

internal static class MiddlewarePipelineExtensions
{
    extension(WebApplication app)
    {
        public WebApplication UseFictionApiPipeline()
        {
            app.UseTrustedProxyForwarding();

            // Configure middleware pipeline
            app.UseExceptionHandler();
            app.UseStatusCodePages(static async statusCodeContext =>
            {
                IProblemDetailsService problemDetailsService = statusCodeContext.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = statusCodeContext.HttpContext,
                    ProblemDetails = new Microsoft.AspNetCore.Mvc.ProblemDetails
                    {
                        Status = statusCodeContext.HttpContext.Response.StatusCode
                    }
                });

            });

            if (app.Environment.IsProduction())
            {
                app.UseCors();
            }
            else
            {
                // In production we use a reverse proxy that handles TLS termination
                // Not normally needed in development, but Keycloak may behave strangely without additional configuration
                app.UseHttpsRedirection();
            }

            app.UseRequestTimeouts();
            app.UseOutputCache();

            // Configure authentication and authorization
            app.UseMiddleware<OAuthProtectedResourceChallengeMiddleware>();
            app.UseAuthentication();
            app.UseMiddleware<AgentReadOnlyScopeMiddleware>();
            app.UseAuthorization();
            app.UseRateLimiter();

            app.UseWhen(
                static context => context.Request.Path.StartsWithSegments("/scalar", StringComparison.Ordinal),
                static scalar => scalar.Use(static (context, next) =>
                {
                    context.Response.Headers.Append("Content-Security-Policy", "frame-ancestors 'none'");
                    return next(context);
                }));

            app.MapOpenApi();

            app.MapScalarApiReference(static o =>
            {
                // Initialize authentication if needed
                o.Authentication ??= new();
                o.Authentication.PreferredSecuritySchemes = ["OAuth2"];

                o.AddHttpAuthentication("JWT", static scheme => scheme
                    .WithDescription("JWT with fiction-api audience."))
                .AddAuthorizationCodeFlow("OAuth2", static flow => flow
                    .WithClientId("fiction-api-docs")
                    .WithSelectedScopes("fiction_api"))
                .WithDefaultHttpClient(ScalarTarget.Shell, ScalarClient.Curl);
            });

            // Map endpoints
            app.MapEndpoints();
            app.MapDefaultEndpoints();
            app.MapApiCatalog();
            app.MapAgentSkills();
            app.MapAiCatalog();

            return app;
        }
    }

}
