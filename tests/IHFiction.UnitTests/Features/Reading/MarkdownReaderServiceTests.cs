using FluentAssertions;

using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.Reading;

namespace IHFiction.UnitTests.Features.Reading;

public sealed class MarkdownReaderServiceTests
{
    [Fact]
    public async Task ResolveAsync_DirectWork_LoadsItsContent()
    {
        Ulid workId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = CreateMeta(workId, isDirectlyReadable: true);
        LinkedOfGetPublishedWorkContentResponse content = CreateContent(workId, "Complete body");
        FakePublishedWorkReader reader = new() { ContentResults = { [workId] = content } };

        Result<MarkdownReaderModel> result = await new MarkdownReaderService(reader)
            .ResolveAsync(workId.ToString(), meta, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        MarkdownReaderModel model = result.Value;
        model.WorkId.Should().Be(workId.ToString());
        model.Content.Should().BeSameAs(content);
    }

    [Fact]
    public async Task ResolveAsync_ContainerWork_RejectsWithoutFetchingAnotherWork()
    {
        Ulid storyId = Ulid.NewUlid();
        Ulid chapterId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse storyMeta = CreateMeta(
            storyId,
            isDirectlyReadable: false,
            defaultReadableWorkId: chapterId,
            readableChildren: [CreateChild(chapterId)]);
        LinkedOfGetPublishedWorkMetaResponse chapterMeta = CreateMeta(chapterId, isDirectlyReadable: true);
        LinkedOfGetPublishedWorkContentResponse content = CreateContent(chapterId, "First chapter body");
        FakePublishedWorkReader reader = new()

        {
            MetaResults = { [chapterId] = chapterMeta },
            ContentResults = { [chapterId] = content }
        };

        Result<MarkdownReaderModel> result = await new MarkdownReaderService(reader)
            .ResolveAsync(storyId.ToString(), storyMeta, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.DomainError!.Code.Should().Be("MarkdownReader.NoReadableContent");
        reader.MetaCalls.Should().Be(0);
        reader.ContentCalls.Should().Be(0);
    }

    [Fact]
    public async Task ResolveAsync_NonReadableWork_ReturnsUnavailable()
    {
        Ulid storyId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse storyMeta = CreateMeta(
            storyId,
            isDirectlyReadable: false,
            defaultReadableWorkId: Ulid.NewUlid(),
            readableChildren: [CreateChild(Ulid.NewUlid())]);

        Result<MarkdownReaderModel> result = await new MarkdownReaderService(new FakePublishedWorkReader())
            .ResolveAsync(storyId.ToString(), storyMeta, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.DomainError.Should().NotBeNull();
        result.DomainError.Code.Should().Be("MarkdownReader.NoReadableContent");
    }

    [Fact]
    public async Task ResolveAsync_ContentFailure_PreservesApiError()
    {
        Ulid workId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = CreateMeta(workId, isDirectlyReadable: true);
        DomainError expected = new("WorkContent.NotPublished", "Work is not published.");
        FakePublishedWorkReader reader = new() { ContentErrors = { [workId] = expected } };

        Result<MarkdownReaderModel> result = await new MarkdownReaderService(reader)
            .ResolveAsync(workId.ToString(), meta, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.DomainError.Should().Be(expected);
    }

    [Fact]
    public async Task ResolveAsync_CanceledRequest_PropagatesCancellation()
    {
        Ulid workId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = CreateMeta(workId, isDirectlyReadable: true);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Func<Task<Result<MarkdownReaderModel>>> action = () => new MarkdownReaderService(new FakePublishedWorkReader())
            .ResolveAsync(workId.ToString(), meta, cancellation.Token)
            .AsTask();

        await action.Should().ThrowAsync<OperationCanceledException>();
    }

    private static LinkedOfGetPublishedWorkMetaResponse CreateMeta(
        Ulid id,
        bool isDirectlyReadable,
        Ulid? defaultReadableWorkId = null,
        ICollection<ReadableWorkItem>? readableChildren = null)
    {
        return new()
        {
            Id = id,
            Title = $"Work {id}",
            WorkType = isDirectlyReadable ? "Chapter" : "Story",
            ReaderKind = isDirectlyReadable ? "Chapter" : "MultiChapter",
            IsDirectlyReadable = isDirectlyReadable,
            DefaultReadableWorkId = defaultReadableWorkId,
            ReadableChildren = readableChildren ?? [],
            Authors = [],
            Links = []
        };
    }


    private static ReadableWorkItem CreateChild(Ulid id)
    {
        return new()
        {
            Id = id,
            Title = $"Chapter {id}",
            Order = 0
        };
    }


    private static LinkedOfGetPublishedWorkContentResponse CreateContent(Ulid id, string body)
    {
        return new()
        {
            Id = id,
            Title = $"Work {id}",
            WorkType = "Chapter",
            Content = body,
            Links = []
        };
    }


    private sealed class FakePublishedWorkReader : IPublishedWorkReader
    {
        public int MetaCalls { get; private set; }
        public int ContentCalls { get; private set; }
        public Dictionary<Ulid, LinkedOfGetPublishedWorkMetaResponse> MetaResults { get; } = [];
        public Dictionary<Ulid, LinkedOfGetPublishedWorkContentResponse> ContentResults { get; } = [];
        public Dictionary<Ulid, DomainError> ContentErrors { get; } = [];

        public ValueTask<Result<LinkedOfGetPublishedWorkMetaResponse>> GetPublishedWorkMetaAsync(
            Ulid id,
            string? fields = null,
            CancellationToken cancellationToken = default)
        {
            MetaCalls++;
            return ValueTask.FromResult(MetaResults.TryGetValue(id, out LinkedOfGetPublishedWorkMetaResponse? value)
                ? Result.Success(value)
                : Result.Failure<LinkedOfGetPublishedWorkMetaResponse>(DomainError.NotFound));
        }

        public ValueTask<Result<LinkedOfGetPublishedWorkContentResponse>> GetPublishedWorkContentAsync(
            Ulid id,
            string? fields = null,
            CancellationToken cancellationToken = default)
        {
            ContentCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(ContentResults.TryGetValue(id, out LinkedOfGetPublishedWorkContentResponse? value)
                ? Result.Success(value)
                : Result.Failure<LinkedOfGetPublishedWorkContentResponse>(
                    ContentErrors.GetValueOrDefault(id, DomainError.NotFound)));
        }
    }
}
