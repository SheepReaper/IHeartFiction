using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;

using IHFiction.FictionApi.Infrastructure;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IHFiction.FictionApi.Extensions;

internal static partial class RateLimitingExtensions
{
    private const int PublicReadsPermits = 120;
    private const int AuthenticatedReadsPermits = 240;
    private const int MutationsPermits = 30;
    private const int AuthPermits = 10;

    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiRateLimiting()
        {
            services.AddRateLimiter(static options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Safe default: every request is limited by public-reads unless its endpoint explicitly
                // selects (or disables) a policy, in which case the endpoint's policy is the only limiter.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(static context =>
                    HasExplicitPolicy(context.GetEndpoint()?.Metadata)
                        ? RateLimitPartition.GetNoLimiter("explicit-policy")
                        : FixedWindow($"ip:{GetClientIp(context)}", PublicReadsPermits));

                options.AddPolicy(RateLimitPolicies.PublicReads, static context =>
                    FixedWindow($"ip:{GetClientIp(context)}", PublicReadsPermits));
                options.AddPolicy(RateLimitPolicies.QualifiedReads, static context =>
                    FixedWindow($"ip:{GetClientIp(context)}", PublicReadsPermits));
                options.AddPolicy(RateLimitPolicies.AuthenticatedReads, static context =>
                    FixedWindow(GetIdentityKey(context), AuthenticatedReadsPermits));
                options.AddPolicy(RateLimitPolicies.Mutations, static context =>
                    FixedWindow(GetIdentityKey(context), MutationsPermits));
                options.AddPolicy(RateLimitPolicies.Auth, static context =>
                    FixedWindow($"ip:{GetClientIp(context)}", AuthPermits));

                options.OnRejected = static async (rejected, cancellationToken) =>
                {
                    HttpContext context = rejected.HttpContext;
                    context.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                    int? retryAfterSeconds = null;
                    if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                    {
                        retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                        context.Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString(CultureInfo.InvariantCulture);
                    }

                    context.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("IHFiction.FictionApi.RateLimiting")
                        .RateLimitRejected(
                            context.GetEndpoint()?.DisplayName ?? context.Request.Path.Value ?? string.Empty,
                            context.Request.Method.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal));

                    ProblemDetails problem = new()

                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = retryAfterSeconds is { } seconds
                            ? $"Rate limit exceeded. Retry after {seconds} seconds."
                            : "Rate limit exceeded. Retry later.",
                        Type = "https://tools.ietf.org/html/rfc6585#section-4",
                    };
                    // The shared ProblemDetails service owns request/trace enrichment.
                    await Results.Problem(problem).ExecuteAsync(context);
                };
            });

            return services;
        }
    }

    extension<TBuilder>(TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        /// <summary>
        /// Assigns a policy to endpoints that have not chosen one: writes use <c>mutations</c>, authorized reads use
        /// <c>authenticated-reads</c>; anything else falls through to the global <c>public-reads</c> default.
        /// Runs after the endpoint is fully built so explicit <c>RequireRateLimiting</c> calls always win.
        /// Adds standard 429 ProblemDetails response metadata unless rate limiting is disabled.
        /// </summary>
        public TBuilder ApplyDefaultRateLimitPolicy()
        {
            builder.Finally(static endpointBuilder =>
            {
                string? policy = ResolveDefaultPolicy(endpointBuilder.Metadata);
                if (policy is not null)
                {
                    endpointBuilder.Metadata.Add(new EnableRateLimitingAttribute(policy));
                }


                if (!endpointBuilder.Metadata.OfType<DisableRateLimitingAttribute>().Any()
                    && !endpointBuilder.Metadata.OfType<IProducesResponseTypeMetadata>()
                        .Any(static response => response.StatusCode == StatusCodes.Status429TooManyRequests))
                {
                    // The same metadata as ProducesProblem, added after opt-out metadata is final.
                    endpointBuilder.Metadata.Add(new ProducesResponseTypeMetadata(
                        StatusCodes.Status429TooManyRequests, typeof(ProblemDetails), ["application/problem+json"]));
                }
            });

            return builder;
        }
    }


    internal static string? ResolveDefaultPolicy(IEnumerable<object>? metadata)
    {
        if (metadata is null || HasExplicitPolicy(metadata))
        {

            return null;
        }


        IList<object> items = metadata as IList<object> ?? [.. metadata];

        bool isRead = items.OfType<HttpMethodMetadata>()
            .All(static m => m.HttpMethods.All(static method =>
                HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)));

        return !isRead ? RateLimitPolicies.Mutations : GetReadPolicy(items);
    }

    private static string? GetReadPolicy(IList<object> items)
    {
        return items.OfType<IAuthorizeData>().Any() && !items.OfType<IAllowAnonymous>().Any()
            ? RateLimitPolicies.AuthenticatedReads
            : null;
    }

    private static bool HasExplicitPolicy(IEnumerable<object>? metadata)
    {
        return metadata is not null && metadata.Any(static m => m is EnableRateLimitingAttribute or DisableRateLimitingAttribute);
    }

    private static string GetClientIp(HttpContext context)
    {
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }


    private static string GetIdentityKey(HttpContext context)
    {
        ClaimsPrincipal user = context.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            string? subject = user.FindFirstValue("sub")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue("client_id")
                ?? user.FindFirstValue("azp");

            if (!string.IsNullOrEmpty(subject))
            {

                return $"sub:{subject}";
            }

        }

        return $"ip:{GetClientIp(context)}";
    }

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit)
    {
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    }


    extension(ILogger logger)
    {
        public void RateLimitRejected(string endpoint, string method)
        {
            LogRateLimitRejected(logger, endpoint, method);
        }

    }

    [LoggerMessage(
    EventId = 401,
    Level = LogLevel.Warning,
    Message = "Rate limit exceeded for {Endpoint} ({Method})")]
    private static partial void LogRateLimitRejected(ILogger logger, string endpoint, string method);

}
