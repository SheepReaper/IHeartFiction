using IHFiction.SharedKernel.Infrastructure;

namespace IHFiction.SharedWeb.Features.Reading;

public sealed record MarkdownReaderModel(
    string WorkId,
    LinkedOfGetPublishedWorkContentResponse Content);

public sealed class MarkdownReaderService(IPublishedWorkReader workReader)
{
    private static readonly DomainError NoReadableContent = new(
        "MarkdownReader.NoReadableContent",
        "This work does not have any published readable content.");

    public async ValueTask<Result<MarkdownReaderModel>> ResolveAsync(
        string requestedWorkId,
        LinkedOfGetPublishedWorkMetaResponse requestedMeta,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestedMeta);

        if (!requestedMeta.IsDirectlyReadable
            || !Ulid.TryParse(requestedWorkId, out Ulid workId)
            || requestedMeta.Id != workId)
        {
            return NoReadableContent;
        }

        Result<LinkedOfGetPublishedWorkContentResponse> contentResult = await workReader.GetPublishedWorkContentAsync(
            workId,
            cancellationToken: cancellationToken);
        return contentResult.IsFailure ? (Result<MarkdownReaderModel>)contentResult.DomainError : (Result<MarkdownReaderModel>)new MarkdownReaderModel(workId.ToString(), contentResult.Value);
    }
}
