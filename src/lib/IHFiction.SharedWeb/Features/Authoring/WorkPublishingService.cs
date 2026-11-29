using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb.Extensions;

namespace IHFiction.SharedWeb.Features.Authoring;

public class WorkPublishingService(FictionApiClient client)
{
    public async ValueTask<Result<LinkedOfPublishWorkResponse>> PublishWorkAsync(
        Ulid id,
        PublishWorkBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
        ? DomainError.EmptyUlid
        : await client.PublishWorkAsync(id, body, fields, cancellationToken).HandleApiException();
    }


    public async ValueTask<Result<LinkedOfPublishWorkResponse>> PublishWorkAsync(
        string id,
        PublishWorkBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await PublishWorkAsync(ulid, body, fields, cancellationToken);
    }

}
