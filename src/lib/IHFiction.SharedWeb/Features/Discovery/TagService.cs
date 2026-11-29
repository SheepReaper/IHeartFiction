using System.Text.Json;

using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb.Extensions;

namespace IHFiction.SharedWeb.Features.Discovery;

public sealed class TagService(FictionApiClient client)
{
    public async ValueTask<Result<ResolveTagLandingResponse>> ResolveAsync(
        string specification,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await client.ResolveTagLandingAsync(specification, cancellationToken);
        }
        catch (ApiException exception)
        {
            string code = exception.StatusCode switch
            {
                400 => "ResolveTagLanding.InvalidSpec",
                404 => "ResolveTagLanding.NotFound",
                409 => "ResolveTagLanding.Conflict",
                _ => "ResolveTagLanding.UpstreamError"
            };
            string description = "Unable to resolve tags. Use one to three comma-separated category:value tags, up to 300 characters.";
            try
            {
                using JsonDocument document = JsonDocument.Parse(exception.Response);
                if (document.RootElement.TryGetProperty("domainError", out JsonElement error)
                    && error.TryGetProperty("description", out JsonElement detail))
                {
                    description = detail.GetString() ?? description;
                }

            }
            catch (JsonException)
            {
                // Non-JSON upstream failures retain the safe fallback message.
            }
            return new DomainError(code, description);
        }
    }

    public ValueTask<Result<LinkedPagedCollectionOfListTagsItem>> ListAsync(
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        return ListAsync(page, pageSize, null, null, cancellationToken);
    }


    public async ValueTask<Result<LinkedPagedCollectionOfListTagsItem>> ListAsync(
        int page,
        int pageSize,
        string? category,
        string? subcategory = null,
        CancellationToken cancellationToken = default)
    {
        return await client.ListTagsAsync(page, pageSize, null, "value", null, category, subcategory, cancellationToken)
            .HandleApiException();
    }

}
