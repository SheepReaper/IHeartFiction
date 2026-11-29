namespace IHFiction.SharedWeb.Features.Reading;

public static class ReaderRoutes
{
    public static string? ContainerDestination(LinkedOfGetPublishedWorkMetaResponse meta)
    {
        ArgumentNullException.ThrowIfNull(meta);
        return meta.IsDirectlyReadable ? null : GetContainerDestination(meta);
    }

    private static string? GetContainerDestination(LinkedOfGetPublishedWorkMetaResponse meta)
    {
        return meta.DefaultReadableWorkId is { } defaultWorkId && defaultWorkId != Ulid.Empty
            ? $"/read/{defaultWorkId}"
            : GetStoryDestination(meta);
    }

    private static string? GetStoryDestination(LinkedOfGetPublishedWorkMetaResponse meta)
    {
        return meta.StoryId is null ? null : GetStoryRoute(meta);
    }


    private static string? GetStoryRoute(LinkedOfGetPublishedWorkMetaResponse meta)
    {
        return meta.WorkType switch
        {
            "Story" => $"/stories/{meta.StoryId}",
            "Book" => $"/stories/{meta.StoryId}#book-{meta.Id}",
            _ => null
        };
    }
}
