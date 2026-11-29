using System.Net;
using System.Text;

using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.Discovery;
using IHFiction.WebClient.Features.Discovery;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.UnitTests.Features.Discovery;

public sealed class TagCanonicalizationMiddlewareTests
{
    [Theory]
    [InlineData("NotFound", 404, "text/html")]
    [InlineData("InvalidSpec", 400, "text/html")]
    [InlineData("Conflict", 409, "text/markdown")]
    public async Task Failure_ReturnsStatusAndUnavailableRepresentation(string suffix, int status, string accept)
    {
        using ResponseHandler handler = new(status,
            $"{{\"status\":{status},\"domainError\":{{\"code\":\"ResolveTagLanding.{suffix}\",\"description\":\"Use /tags/genre:drama\"}}}}");
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://api.example/") };
        DefaultHttpContext context = new();
        context.Request.Method = "GET";
        context.Request.Path = "/tags/drama";
        context.Request.Headers.Accept = accept;
        context.Response.Body = new MemoryStream();
        bool invoked = false;
        TagCanonicalizationMiddleware middleware = new(_ => { invoked = true; return Task.CompletedTask; });
        await middleware.InvokeAsync(context, new TagService(new FictionApiClient(http)), new TagLandingRequestContext());
        Assert.False(invoked);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.StartsWith(accept, context.Response.ContentType);
        Assert.Equal("noindex", context.Response.Headers["X-Robots-Tag"]);
        context.Response.Body.Position = 0;
        using StreamReader reader = new(context.Response.Body);
        Assert.Contains("Tag page unavailable", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task Alias_PermanentlyRedirectsAndPreservesQuery(string method)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().BuildServiceProvider();
        using ResponseHandler handler = new(200, "{\"canonicalSpec\":\"genre:drama\",\"tags\":[],\"storyCount\":1}");
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://api.example/") };
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.RequestServices = services;
        context.Request.Path = "/tags/Drama";
        context.Request.QueryString = new QueryString("?page=2");
        TagCanonicalizationMiddleware middleware = new(static _ => throw new InvalidOperationException("Must redirect before rendering."));
        await middleware.InvokeAsync(context, new TagService(new FictionApiClient(http)), new TagLandingRequestContext());
        Assert.Equal(301, context.Response.StatusCode);
        Assert.Equal("/tags/genre:drama?page=2", context.Response.Headers.Location);
    }

    private sealed class ResponseHandler(int status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/problem+json")
            });
        }

    }
}
