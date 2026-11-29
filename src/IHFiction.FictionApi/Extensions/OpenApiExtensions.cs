using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Features.Discovery;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.Linking;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.OpenApi;

using MongoDB.Bson;

namespace IHFiction.FictionApi.Extensions;

internal static class OpenApiExtensions
{
    private static Func<OpenApiDocument, OpenApiDocumentTransformerContext, CancellationToken, Task> CreatePrimaryDocumentTransformer(string? oidcScheme)
    {
        return async (document, context, cancellationToken) =>
    {
        OpenIdConnectOptions options = context.ApplicationServices
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(oidcScheme);

        document.Security ??= [];

        // Skip OAuth2 configuration when running under API description server during build
        bool isApiDescriptionServer = Environment.CommandLine.Contains("GetDocument.Insider", StringComparison.OrdinalIgnoreCase);

        if (!isApiDescriptionServer && options.ConfigurationManager is not null)
        {
            OpenIdConnectConfiguration oidcConfig = await options.ConfigurationManager.GetConfigurationAsync(cancellationToken);

            document.AddComponent("OAuth2", new OpenApiSecurityScheme()
            {
                Description = "OAuth 2.0 authentication with OpenID Connect.",
                Flows = new()
                {
                    AuthorizationCode = new()
                    {
                        AuthorizationUrl = new(oidcConfig.AuthorizationEndpoint),
                        RefreshUrl = new(oidcConfig.TokenEndpoint),
                        Scopes = new Dictionary<string, string>
                        {
                            {"fiction_api", "Grants access to authenticated methods."}
                        },
                        TokenUrl = new(oidcConfig.TokenEndpoint)
                    }
                },
                Type = SecuritySchemeType.OAuth2
            });

            document.Security.Add(new()
            {
                {new("OAuth2", document), ["fiction_api"]}
            });
        }

        if (options.MetadataAddress is not null)
        {
            document.AddComponent("OpenIdConnect", new OpenApiSecurityScheme()
            {
                Description = "OpenID Connect authentication.",
                OpenIdConnectUrl = new(options.MetadataAddress),
                Type = SecuritySchemeType.OpenIdConnect
            });

            document.Security.Add(new()
            {
                {new("OpenIdConnect", document), ["fiction_api"]}
            });
        }

        document.AddComponent("JWT", new OpenApiSecurityScheme()
        {
            BearerFormat = "JWT",
            Description = "JWT Bearer token authentication.",
            Scheme = OpenApiConstants.Bearer,
            Type = SecuritySchemeType.Http
        });

        document.Security.Add(new()
        {
            {new("JWT", document), []}
        });

        document.Info = new(document.Info)
        {
            // Title and version are already set
            Contact = new() { Email = "bgonza868+fictionadmin@gmail.com", Name = "Bryan Gonzalez" },
            Description = """
                I❤️Fiction platform public reading, discovery, and authoring API.

                ### Anonymous Public Reading (No Authentication Required)
                All public discovery and reading endpoints (`GET /stories`, `GET /stories/{id}`, `GET /stories/{id}/chapters`, `GET /chapters/{id}/content`, `GET /stories/{id}/content`, `GET /works/{id}/meta`, `GET /works/{id}/content`, `GET /tags`, `GET /tags/resolve`, `GET /authors`, `GET /authors/{id}`) declare `security: []` and work **anonymously without an `Authorization` header**:

                1. **Discover stories:** `GET /stories?Page=1&PageSize=10` (or discover tag keys via `GET /tags` and filter with `TagKey`).
                2. **Inspect story & chapters:** `GET /stories/{id}` or `GET /stories/{id}/chapters` (each chapter item's `rel="self"` link points to `/chapters/{chapterId}/content`).
                3. **Read prose Markdown:** `GET /chapters/{id}/content` or `GET /works/{id}/content`.

                ### Authenticated Operations
                Authoring, account management (`/me/*`), and administrative endpoints require OAuth 2.0 / Bearer authentication (`401 Unauthorized` responses include `WWW-Authenticate` pointing to `/.well-known/oauth-protected-resource`). Delegated read-only agent authentication is documented at `https://iheartfiction.net/auth.md`, and the complete agent reading skill is published at `https://iheartfiction.net/.well-known/agent-skills/read-iheartfiction-content/SKILL.md`.
                """,
            License = new() { Name = "MIT License", Identifier = "MIT" },
            Summary = "I❤️Fiction API - anonymous public fiction discovery and reading, plus authenticated authoring.",
            TermsOfService = new("https://iheartfiction.net/terms")
        };

        if (document.Paths is { Count: > 0 } paths)
        {
            static bool HasAnonymousGet(IOpenApiPathItem item)
            {
                return item.Operations is not null
                && item.Operations.TryGetValue(HttpMethod.Get, out OpenApiOperation? getOp)
                && getOp.Security is { Count: 0 };
            }

            static int GetMethodPriority(HttpMethod method)
            {
                return method.Method switch
                {
                    "GET" => 0,
                    "POST" => 1,
                    "PUT" => 2,
                    "PATCH" => 3,
                    "DELETE" => 4,
                    _ => 5
                };
            }


            List<KeyValuePair<string, IOpenApiPathItem>> orderedPaths = [.. paths
                .OrderBy(kvp => HasAnonymousGet(kvp.Value) ? 0 : 1)
                .ThenBy(kvp => kvp.Key.Count(ch => ch == '/'))
                .ThenBy(kvp => kvp.Key, StringComparer.Ordinal)];

            paths.Clear();
            foreach ((string? pathKey, IOpenApiPathItem? pathItem) in orderedPaths)
            {
                if (pathItem is OpenApiPathItem concreteItem && concreteItem.Operations is { Count: > 1 } ops)
                {
                    List<KeyValuePair<HttpMethod, OpenApiOperation>> orderedOps = [.. ops.OrderBy(op => GetMethodPriority(op.Key))];
                    ops.Clear();
                    foreach ((HttpMethod? method, OpenApiOperation? operation) in orderedOps)
                    {
                        ops[method] = operation;
                    }
                }

                paths[pathKey] = pathItem;
            }
        }

        if (document.Tags is { } tags)
        {
            foreach (OpenApiTag tag in tags)
            {
                tag.Description = ApiTags.GetDescription(tag.Name) ?? tag.Description;
            }

            document.Tags = tags
                .OrderBy(tag => ApiTags.GetDisplayOrder(tag.Name))
                .ThenBy(tag => tag.Name, StringComparer.Ordinal)
                .ToHashSet();
        }
    };
    }


    private static async Task SchemaTransformer(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        Type dt = context.JsonPropertyInfo?.PropertyType ?? context.ParameterDescription?.Type ?? context.JsonTypeInfo.Type;
        Type ut = Nullable.GetUnderlyingType(dt) ?? dt;
        bool isNullable = Nullable.GetUnderlyingType(dt) is not null || (schema.Type.HasValue && schema.Type.Value.HasFlag(JsonSchemaType.Null));

        if (ut == typeof(Ulid))
        {
            schema.Type = JsonSchemaType.String | (isNullable ? JsonSchemaType.Null : 0);
            schema.Description = "Universally Unique Lexicographically Sortable Identifier";
            schema.Format = "ulid";
            schema.Examples = ["01ARZ3NDEKTSV4RRFFQ69G5FAV"];
            schema.Pattern = "^[0-9A-HJKMNP-TV-Z]{26}$";
        }

        if (ut == typeof(ObjectId))
        {
            schema.Type = JsonSchemaType.String | (isNullable ? JsonSchemaType.Null : 0);
            schema.Description = "MongoDB ObjectId";
            schema.Format = "objectid";
            schema.Examples = ["507f191e810c19729de860ea"];
            schema.Pattern = "^[a-fA-F0-9]{24}$";
        }

        if (ut == typeof(ProblemDetails) || ut == typeof(HttpValidationProblemDetails))
        {
            void Desc(string name, string text)
            {
                if (schema.Properties?.TryGetValue(name, out IOpenApiSchema? prop) ?? false)
                {
                    prop.Description ??= text;
                }

            }

            Desc("type", "A URI reference [RFC3986] that identifies the problem type.");
            Desc("title", "A short, human-readable summary of the problem type.");
            Desc("status", "The HTTP status code([RFC7231], Section 6) generated by the origin server for this occurrence of the problem.");
            Desc("detail", "A human-readable explanation specific to this occurrence of the problem.");
            Desc("instance", "A URI reference that identifies the specific occurrence of the problem.");
            Desc("errors", "A dictionary of validation errors keyed by field name.");
        }

        if (ut == typeof(ProblemDetails))
        {
            schema.Description ??= "Standard RFC 7807/9457 problem details payload.";
        }

        if (ut == typeof(HttpValidationProblemDetails))
        {
            schema.Description ??= "An extension of the Standard RFC 7807/9457 problem details payload to include validation errors.";
        }

        static bool IsSeq(Type x)
        {
            return x.IsGenericType
            && (x.GetGenericTypeDefinition() == typeof(IQueryable<>)
                || x.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        }


        if (IsSeq(ut) && schema is OpenApiSchema arr && arr.Items is null)
        {
            Type itemType = ut.GetGenericArguments()[0];

            OpenApiSchema item = await context.GetOrCreateSchemaAsync(itemType, null, ct);

            arr.Items = item is { DynamicRef: not null } r
                ? new OpenApiSchema { DynamicRef = r.DynamicRef }
                : item;
        }

        if (ut.IsGenericType && ut.GetGenericTypeDefinition() == typeof(Linked<>))
        {
            Type innerType = ut.GetGenericArguments()[0];
            OpenApiSchema inner = await context.GetOrCreateSchemaAsync(innerType, null, ct);
            OpenApiSchema links = await context.GetOrCreateSchemaAsync(typeof(IEnumerable<LinkItem>), null, ct);
            string linksName = context.JsonTypeInfo.Options.PropertyNamingPolicy?.ConvertName(nameof(ILinks.Links)) ?? nameof(ILinks.Links);

            schema.Type = JsonSchemaType.Object;
            schema.Properties?.Clear();
            schema.AllOf = null;
            schema.Required = new HashSet<string> { linksName };
            schema.Properties = new Dictionary<string, IOpenApiSchema>
            {
                [linksName] = links
            };

            // This flattens the schema for NSwag to handle it correctly.
            if (inner.Properties != null)
            {
                foreach (KeyValuePair<string, IOpenApiSchema> property in inner.Properties)
                {
                    schema.Properties?.Add(property);
                }
            }

            if (inner.Required != null)
            {
                foreach (string required in inner.Required)
                {
                    schema.Required?.Add(required);
                }
            }
        }
    }

    private static Task OperationTransformer(OpenApiOperation op, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<DisableRateLimitingAttribute>().Any()
            && op.Responses?.TryGetValue("429", out IOpenApiResponse? response) == true
            && response is OpenApiResponse rateLimitResponse)
        {
            rateLimitResponse.Headers ??= new Dictionary<string, IOpenApiHeader>();
            rateLimitResponse.Headers.TryAdd("Retry-After", new OpenApiHeader
            {
                Description = "When a retry estimate is available, the number of seconds to wait before retrying. "
                    + "Emitted as a positive integer delay in seconds, not an HTTP date. "
                    + "Wait at least this long before retrying; a retry is not guaranteed to succeed. "
                    + "If absent, use backoff rather than retrying immediately.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1" }
            });
        }

        bool allowAnonymous = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<IAllowAnonymous>()
            .Any();

        if (allowAnonymous)
        {
            op.Security = [];
        }


        IList<IOpenApiParameter> parameters = op.Parameters ?? [];
        bool isPublishedStories = op.OperationId == ListPublishedStories.EndpointName;

        for (int i = 0; i < parameters.Count; i++)
        {
            if (parameters[i].Name?.Equals("fields", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                parameters[i] = parameters[i].With(
                    description: isPublishedStories
                        ? "Comma-separated story item fields. Supported values: storyId, title, description, publishedAt, updatedAt, hasContent, hasChapters, hasBooks, hasCoverImage, chapterCount, authorId, authorName, readCount, completionStatus. The paginated envelope and links are always retained."
                        : "Comma-separated list of fields to include in the response",
                    example: isPublishedStories ? "storyId,title,authorName,chapterCount" : "name,createdAt");
            }

            if (parameters[i].Name?.Equals("sort", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                parameters[i] = parameters[i].With(
                    description: isPublishedStories
                        ? "Comma-separated sort terms using publishedAt, title, or updatedAt. Append asc or desc to each field; direction defaults to asc."
                        : "Comma-separated list of fields and sort directions to sort results by",
                    example: isPublishedStories ? "title asc,updatedAt desc" : "name asc, createdAt desc");
            }

            if (parameters[i].Name?.Equals("q", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                parameters[i] = parameters[i].With(
                    description: "Simple string to find in supported object fields.",
                    example: "my_term");
            }

            if (parameters[i].Name?.Equals("page", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                parameters[i] = parameters[i].With(
                    description: "1-indexed page number for pagination",
                    example: "1");
            }

            if (parameters[i].Name?.Equals("pageSize", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                parameters[i] = parameters[i].With(
                    description: "Number of items to return per page",
                    example: "50");
            }
        }

        return Task.CompletedTask;
    }

    extension(IServiceCollection services)
    {
        public IServiceCollection AddOpenApiWithAuth(string? oidcScheme = null)
        {
            services.AddOpenApi(options =>
            {
                // Preserve the published document version for generated clients.
                options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
                options
                    .AddDocumentTransformer(CreatePrimaryDocumentTransformer(oidcScheme))
                    .AddSchemaTransformer(SchemaTransformer)
                    .AddOperationTransformer(OperationTransformer);
            });

            // Skip cloudflare OpenAPI document when running under API description server
            bool isApiDescriptionServer = Environment.CommandLine.Contains("GetDocument.Insider", StringComparison.OrdinalIgnoreCase);

            return isApiDescriptionServer
                ? services
                : services.AddOpenApi("cloudflare", options =>
            {
                options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;

                options
                    .AddDocumentTransformer(CreatePrimaryDocumentTransformer(oidcScheme))
                    .AddDocumentTransformer((doc, ctx, ct) =>
                    {
                        Uri baseUrl = ctx.ApplicationServices
                            .GetRequiredService<IOptions<BaseUrlOptions>>()
                            .Value.BaseUrl!;

                        doc.Servers = [new() { Url = baseUrl.ToString().TrimEnd('/') }];

                        return Task.CompletedTask;
                    })
                    .AddSchemaTransformer(SchemaTransformer)
                    .AddOperationTransformer(OperationTransformer);
            });
        }
    }

    extension(IOpenApiParameter parameter)
    {
        public OpenApiParameter With(string? description = null, string? example = null)
        {
            return new()
            {
                Name = parameter.Name,
                AllowReserved = parameter.AllowReserved,
                Content = parameter.Content,
                Deprecated = parameter.Deprecated,
                Examples = parameter.Examples,
                Extensions = parameter.Extensions,
                In = parameter.In,
                Required = parameter.Required,
                Schema = parameter.Schema,
                Style = parameter.Style,
                Description = description,
                Example = example,
            };
        }
    }
}
