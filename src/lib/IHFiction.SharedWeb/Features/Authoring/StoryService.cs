using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb.Extensions;

using Microsoft.Extensions.Logging;

namespace IHFiction.SharedWeb.Features.Authoring;

public partial class StoryService(FictionApiClient client, ILogger<StoryService> logger)
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Error,
        Message = "Failed to upload story cover for story {StoryId}")]
    private partial void LogUploadStoryCoverFailed(Ulid storyId);

    public async ValueTask<Result<LinkedPagedCollectionOfListTagsItem>> ListTagsAsync(
        string? search = null,
        int? pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return await client.ListTagsAsync(
                page: 1,
                pageSize: pageSize,
                q: search,
                sort: "value",
                fields: null,
                category: null,
                subcategory: null,
                cancellationToken: cancellationToken).HandleApiException();
    }


    public async ValueTask<Result<LinkedOfAddTagsToStoryResponse>> AddTagsToStoryAsync(
        Ulid storyId,
        IReadOnlyCollection<string> tags,
        CancellationToken cancellationToken = default)
    {
        if (storyId == Ulid.Empty)
        {
            return DomainError.EmptyUlid;
        }

        ArgumentNullException.ThrowIfNull(tags);

        return tags.Count == 0
            ? (Result<LinkedOfAddTagsToStoryResponse>)new DomainError("StoryService.AddTagsToStory", "At least one tag must be provided.")
            : await client.AddTagsToStoryAsync(
            storyId,
            new AddTagsToStoryBody { Tags = [.. tags] },
            null,
            cancellationToken).HandleApiException();
    }


    public async ValueTask<Result> PublishWorkAsync(
        Ulid id,
        bool publishAll = false,
        CancellationToken cancellationToken = default)
    {
        return id == Ulid.Empty
            ? DomainError.EmptyUlid
            : await client.PublishWorkAsync(id, new() { PublishAll = publishAll }, null, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result> PublishWorkAsync(
        string id,
        bool publishAll = false,
        CancellationToken cancellationToken = default)
    {
        return !Ulid.TryParse(id, out Ulid ulid)
                ? DomainError.InvalidUlid
                : await PublishWorkAsync(ulid, publishAll, cancellationToken);
    }

    public async ValueTask<Result> ConvertStoryTypeAsync(
        Ulid id,
        ConvertStoryTypeBody body,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
            ? DomainError.EmptyUlid
            : await client.ConvertStoryTypeAsync(id, body, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result> ConvertStoryTypeAsync(
        string id,
        ConvertStoryTypeBody body,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await ConvertStoryTypeAsync(ulid, body, cancellationToken);
    }

    public async ValueTask<Result<LinkedOfUnpublishStoryResponse>> UnpublishStoryAsync(
        Ulid id,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
            ? DomainError.EmptyUlid
            : await client.UnpublishStoryAsync(id, fields, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result<LinkedOfUnpublishStoryResponse>> UnpublishStoryAsync(
        string id,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await UnpublishStoryAsync(ulid, fields, cancellationToken);
    }

    public async ValueTask<Result> DeleteStoryAsync(
        Ulid id,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
        ? DomainError.EmptyUlid
        : await client.DeleteStoryAsync(id, cancellationToken).HandleApiException();
    }


    public async ValueTask<Result> DeleteStoryAsync(
        string id,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await DeleteStoryAsync(ulid, cancellationToken);
    }


    public async ValueTask<Result<LinkedOfCreateStoryResponse>> CreateStoryAsync(
        CreateStoryBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return await client.CreateStoryAsync(body, fields, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result<LinkedOfUpdateStoryMetadataResponse>> UpdateStoryMetadataAsync(
        Ulid id,
        UpdateStoryMetadataBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
        ? DomainError.EmptyUlid
        : await client.UpdateStoryMetadataAsync(id, body, fields, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result<LinkedOfUpdateStoryMetadataResponse>> UpdateStoryMetadataAsync(
        string id,
        UpdateStoryMetadataBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await UpdateStoryMetadataAsync(ulid, body, fields, cancellationToken);
    }

    public async ValueTask<Result<LinkedOfUpdateStoryContentResponse>> UpdateStoryContentAsync(
        Ulid id,
        UpdateStoryContentBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
        ? DomainError.EmptyUlid
        : await client.UpdateStoryContentAsync(id, body, fields, cancellationToken).HandleApiException();
    }

    public async ValueTask<Result<LinkedOfUpdateStoryContentResponse>> UpdateStoryContentAsync(
        string id,
        UpdateStoryContentBody body,
        string? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        return !Ulid.TryParse(id, out Ulid ulid)
        ? DomainError.InvalidUlid
        : await UpdateStoryContentAsync(ulid, body, fields, cancellationToken);
    }

    public async ValueTask<Result<LinkedOfDeleteStoryCoverResponse>> DeleteStoryCoverAsync(
        Ulid id,
        CancellationToken cancellationToken = default
    )
    {
        return id == Ulid.Empty
        ? DomainError.EmptyUlid
        : await client.DeleteStoryCoverAsync(id, cancellationToken).HandleApiException();
    }


    public async ValueTask<Result<LinkedOfUploadStoryCoverResponse>> UploadStoryCoverAsync(
        Ulid id,
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (id == Ulid.Empty)
        {
            return DomainError.EmptyUlid;
        }

        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        try
        {
            return await client.UploadStoryCoverAsync(
                id,
                new(content, fileName, contentType),
                cancellationToken).HandleApiException();
        }
        catch (Exception ex) when (ex is HttpRequestException
            or IOException
            or InvalidOperationException
            or FormatException
            or NotSupportedException
            or ObjectDisposedException
            or TaskCanceledException)
        {
            LogUploadStoryCoverFailed(id);
            return new DomainError("StoryService.UploadStoryCover", $"Failed to upload story cover: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
