using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using IHFiction.SharedWeb.Configuration;
using IHFiction.SharedWeb.Features.Reading;
using IHFiction.SharedWeb.Reporting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using static IHFiction.SharedWeb.Csp.CspConstants;

namespace IHFiction.SharedWeb.Csp;

public static partial class Extensions
{
    extension(ILogger logger)
    {
        private void LogCspReport(string? documentUri, string? blockedUri, string? violatedDirective, string bodyHash, bool truncated)
        {
            LogCspReportCore(logger, documentUri, blockedUri, violatedDirective, bodyHash, truncated);
        }
    }

    [LoggerMessage(
    EventId = 1,
    Level = LogLevel.Warning,
    Message = "CSP report: documentUri={documentUri}, blockedUri={blockedUri}, violatedDirective={violatedDirective}, bodyHash={bodyHash}, truncated={truncated}")]
    private static partial void LogCspReportCore(ILogger logger, string? documentUri, string? blockedUri, string? violatedDirective, string bodyHash, bool truncated);


    public const string NonceMiddlewareKey = $"{nameof(CspNonceMiddleware)}_Registered";
    public const string CspMiddlewareKey = $"{nameof(CspPolicyMiddleware)}_Registered";

    extension(IServiceCollection services)
    {
        public IServiceCollection AddCspProvider()
        {
            services.AddSingleton(static sp =>
            {
                SiteUrlOptions siteUrlOptions = sp.GetRequiredService<IOptions<SiteUrlOptions>>().Value;
                DisqusOptions disqusOptions = sp.GetRequiredService<IOptions<DisqusOptions>>().Value;

                string authority = sp.GetRequiredService<IConfiguration>()["OidcAuthority"]
                    ?? throw new InvalidOperationException("OidcAuthority configuration is required for CSP form redirects.");
                return new CspPolicyProvider(siteUrlOptions, disqusOptions, sp.GetRequiredService<IHostEnvironment>(), new Uri(authority, UriKind.Absolute));
            });

            return services;
        }
    }

    extension(IApplicationBuilder builder)
    {
        public IApplicationBuilder UseNonce()
        {
            ArgumentNullException.ThrowIfNull(builder);

            if (builder.Properties.ContainsKey(NonceMiddlewareKey))
            {
                return builder;
            }

            builder.Properties[NonceMiddlewareKey] = true;

            builder.UseMiddleware<CspNonceMiddleware>();


            return builder;
        }

        public IApplicationBuilder UseCsp()
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.UseNonce();

            if (builder.Properties.ContainsKey(CspMiddlewareKey))
            {
                return builder;
            }

            builder.Properties[CspMiddlewareKey] = true;

            builder.UseMiddleware<CspPolicyMiddleware>();


            return builder;
        }
    }

    extension(IEndpointRouteBuilder builder)
    {
        public IEndpointConventionBuilder MapCspReportingEndpoint()
        {
            return builder.MapPost(CspReportsEndpoint, static async (
                HttpContext ctx,
                ILoggerFactory logFac,
                CspReportStorageService storage,
                CancellationToken cancellationToken) =>
        {
            ILogger logger = logFac.CreateLogger("csp-report-handler");

            const int maxReportSize = 64 * 1024; // 64KB cap for reports
            string body;
            bool truncated = false;

            // Respect Content-Length when present and avoid reading huge bodies
            if (ctx.Request.ContentLength.HasValue && ctx.Request.ContentLength.Value > maxReportSize)
            {
                using StreamReader sr = new(ctx.Request.Body, Encoding.UTF8);
                char[] buffer = new char[maxReportSize];
                int read = await sr.ReadBlockAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                body = new string(buffer, 0, read);
                truncated = true;
            }
            else
            {
                using StreamReader sr = new(ctx.Request.Body, Encoding.UTF8);
                body = await sr.ReadToEndAsync(cancellationToken);
                if (body.Length > maxReportSize)
                {
                    body = body[..maxReportSize];
                    truncated = true;
                }
            }

            // Compute fingerprint for traceability (log this instead of raw content)
            byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(body));
            string bodyHash = Convert.ToBase64String(hashBytes);

            if (!BrowserReportParser.IsSupportedContentType(ctx.Request.ContentType))
            {
                logger.LogCspReport(null, null, null, bodyHash, truncated);
                await TypedResults.Ok().ExecuteAsync(ctx);
                return;
            }

            try
            {
                IReadOnlyList<BrowserReport> reports = BrowserReportParser.DeserializeReports(ctx.Request.ContentType, body);
                foreach (CspReportBody? reportBody in reports.OfType<CspViolationReport>().Select(static report => report.Body))
                {
                    logger.LogCspReport(
                        reportBody.DocumentUrl,
                        reportBody.BlockedUrl,
                        reportBody.EffectiveDirective,
                        bodyHash,
                        truncated);
                }

                await storage.StoreAsync(reports, cancellationToken);
            }
            catch (JsonException)
            {
                // Parsing failed — do not log body. Keep only hash and truncated flag.
                logger.LogCspReport(null, null, null, bodyHash, truncated);
            }

            await TypedResults.Ok().ExecuteAsync(ctx);
        });
        }
    }
}
