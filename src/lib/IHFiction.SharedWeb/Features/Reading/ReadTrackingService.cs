using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb.Extensions;
using IHFiction.SharedWeb.Services;

namespace IHFiction.SharedWeb.Features.Reading;

public sealed class ReadTrackingService(IFictionApiClient client, DeviceIdentityService deviceIdentity)
{
    public async Task<Result<RecordWorkReadResponse>> RecordQualifiedReadAsync(
        Ulid workId,
        int activeSeconds,
        CancellationToken cancellationToken = default)
    {
        RecordWorkReadBody body = new()

        {
            ActiveSeconds = activeSeconds,
            HasMeaningfulInteraction = true
        };

        return await client.RecordWorkReadAsync(workId, body, await deviceIdentity.GetOrCreateAsync(), cancellationToken)
            .HandleApiException();
    }
}
