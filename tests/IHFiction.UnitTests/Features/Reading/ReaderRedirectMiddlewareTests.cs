using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.Reading;
using IHFiction.WebClient.Features.Reading;

using Microsoft.AspNetCore.Http;

namespace IHFiction.UnitTests.Features.Reading;

public sealed class ReaderRedirectMiddlewareTests
{
    [Theory]
    [InlineData("GET", "text/html", "Story")]
    [InlineData("GET", "text/markdown", "Story")]
    [InlineData("GET", "text/html", "Book")]
    [InlineData("GET", "text/markdown", "Book")]
    [InlineData("HEAD", "text/html", "Book")]
    public async Task ContainerWithDefaultReadableWork_RedirectsToFirstReadableWork(string method, string accept, string type)
    {
        Ulid id = Ulid.NewUlid();
        Ulid storyId = type == "Story" ? id : Ulid.NewUlid();
        Ulid defaultReadableWorkId = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = new()

        {
            Id = id,
            StoryId = storyId,
            WorkType = type,
            IsDirectlyReadable = false,
            DefaultReadableWorkId = defaultReadableWorkId,
            Authors = [],
            ReadableChildren = [],
            Links = []
        };
        DefaultHttpContext context = Context(id, method, accept);
        ReaderRedirectMiddleware middleware = new(static _ => throw new InvalidOperationException("Must not render."));
        await middleware.InvokeAsync(context, new FakeReader(Result.Success(meta)));
        Assert.Equal(303, context.Response.StatusCode);
        Assert.Equal($"/read/{defaultReadableWorkId}", context.Response.Headers.Location);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Theory]
    [InlineData("GET", "text/html", "Story")]
    [InlineData("GET", "text/markdown", "Story")]
    [InlineData("GET", "text/html", "Book")]
    [InlineData("GET", "text/markdown", "Book")]
    [InlineData("HEAD", "text/html", "Book")]
    public async Task EmptyContainer_RedirectsToStoryDetailFallbackBeforeRenderingOrFetchingContent(string method, string accept, string type)
    {
        Ulid id = Ulid.NewUlid();
        Ulid storyId = type == "Story" ? id : Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = new()

        {
            Id = id,
            StoryId = storyId,
            WorkType = type,
            IsDirectlyReadable = false,
            DefaultReadableWorkId = null,
            Authors = [],
            ReadableChildren = [],
            Links = []
        };
        DefaultHttpContext context = Context(id, method, accept);
        ReaderRedirectMiddleware middleware = new(static _ => throw new InvalidOperationException("Must not render."));
        await middleware.InvokeAsync(context, new FakeReader(Result.Success(meta)));
        Assert.Equal(303, context.Response.StatusCode);
        Assert.Equal($"/stories/{storyId}" + (type == "Book" ? $"#book-{id}" : ""), context.Response.Headers.Location);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Theory]
    [InlineData("Story")]
    [InlineData("Chapter")]
    public async Task DirectWork_ReusesMetadataWithoutRedirect(string type)
    {
        Ulid id = Ulid.NewUlid();
        LinkedOfGetPublishedWorkMetaResponse meta = new() { Id = id, WorkType = type, IsDirectlyReadable = true };
        DefaultHttpContext context = Context(id);
        bool invoked = false;
        await new ReaderRedirectMiddleware(_ => { invoked = true; return Task.CompletedTask; })
            .InvokeAsync(context, new FakeReader(Result.Success(meta)));
        Assert.True(invoked);
        Assert.Empty(context.Response.Headers.Location.ToString());
        Assert.Same(meta, context.Items[typeof(LinkedOfGetPublishedWorkMetaResponse)]);
    }

    [Theory]
    [InlineData("Work.NotFound")]
    [InlineData("Story.NotPublished")]
    [InlineData("Book.NotPublished")]
    public async Task UnavailableWork_DoesNotRedirectOrExposeMetadata(string code)
    {
        DefaultHttpContext context = Context(Ulid.NewUlid());
        bool invoked = false;
        await new ReaderRedirectMiddleware(_ => { invoked = true; return Task.CompletedTask; })
            .InvokeAsync(context, new FakeReader(Result.Failure<LinkedOfGetPublishedWorkMetaResponse>(new DomainError(code, "Unavailable"))));
        Assert.True(invoked);
        Assert.Empty(context.Response.Headers.Location.ToString());
        Assert.Empty(context.Items);
    }

    private static DefaultHttpContext Context(Ulid id, string method = "GET", string accept = "text/html")
    {
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.Request.Path = $"/read/{id}";
        context.Request.Headers.Accept = accept;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private sealed class FakeReader(Result<LinkedOfGetPublishedWorkMetaResponse> result) : IPublishedWorkReader
    {
        public ValueTask<Result<LinkedOfGetPublishedWorkMetaResponse>> GetPublishedWorkMetaAsync(
            Ulid id, string? fields = null, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(result);
        }


        public ValueTask<Result<LinkedOfGetPublishedWorkContentResponse>> GetPublishedWorkContentAsync(
                    Ulid id, string? fields = null, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Routing must not fetch a body.");
        }

    }
}
