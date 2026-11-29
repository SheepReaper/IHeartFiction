using System.Net.Mime;

using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.ApiCatalog;

using Microsoft.Extensions.Options;

namespace IHFiction.FictionApi.Features.AgentAccess;

internal static class ApiCatalogExtensions
{
    private const string LinksetMediaTypeName = "application/linkset+json";
    private const string OpenApiMediaTypeName = "application/vnd.oai.openapi+json";
    private const string DefaultPattern = "/.well-known/api-catalog";
    private const string LinksetContentType = $"{LinksetMediaTypeName}; profile=\"https://www.rfc-editor.org/info/rfc9727\"";

    extension(IEndpointRouteBuilder builder)
    {
        public RouteHandlerBuilder MapApiCatalog(string pattern = DefaultPattern)
        {
            builder
                .MapMethods(pattern, [HttpMethods.Head], (HttpContext context, IOptions<BaseUrlOptions> options) =>
                {
                    Uri catalog = new(options.Value.BaseUrl!, pattern);

                    context.Response.Headers.Link = $"<{catalog}>; rel=\"api-catalog\"; type=\"{LinksetMediaTypeName}\"";

                    return Results.Ok();
                })
                .ExcludeFromDescription();

            return builder
                .MapGet(pattern, (IOptions<BaseUrlOptions> options) =>
                {
                    string origin = options.Value.BaseUrl!.ToString().TrimEnd('/');

                    LinksetDocument catalog = new([
                        new(
                        Anchor: $"{origin}/",
                        ServiceDescription: [
                            new(
                                $"{origin}/openapi/v1.json",
                                OpenApiMediaTypeName
                            )
                        ],
                        ServiceDocumentation: [
                            new(
                                $"{origin}/scalar/v1",
                                MediaTypeNames.Text.Html
                            )
                        ]
                    )
                    ]);

                    return Results.Json(catalog, contentType: LinksetContentType);
                })
                .ExcludeFromDescription();
        }
    }

}
