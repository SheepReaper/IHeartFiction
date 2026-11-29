using FluentAssertions;

using IHFiction.SharedWeb.Configuration;
using IHFiction.WebClient.Features.AgentAccess;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace IHFiction.UnitTests.Features.AgentAccess;

public sealed class HomepageLinkHeaderMiddlewareTests
{
    [Theory]
    [InlineData("GET", "/")]
    [InlineData("HEAD", "/")]
    [InlineData("GET", "/stories")]
    [InlineData("GET", "/stories/01J00000000000000000000000")]
    [InlineData("GET", "/read/01J00000000000000000000000")]
    public async Task InvokeAsync_ForSuccessfulHomepage_AddsDiscoveryLinks(string method, string path)
    {
        DefaultHttpContext context = CreateContext(method, path);
        HomepageLinkHeaderMiddleware sut = CreateMiddleware(StatusCodes.Status200OK);

        await sut.InvokeAsync(context, Options.Create(new ApiUrlOptions
        {
            BaseUrl = new Uri("https://api.example.test"),
        }));

        context.Response.Headers.Link.Should().BeEquivalentTo([
            "</.well-known/api-catalog>; rel=\"api-catalog\"; type=\"application/linkset+json\"",
            "</.well-known/ai-catalog.json>; rel=\"ai-catalog\"; type=\"application/json\"",
            "</.well-known/agent-skills/index.json>; rel=\"agent-skills\"; type=\"application/vnd.agentskills.v0.2.0+json\"",
            "<https://api.example.test/.well-known/oauth-protected-resource>; rel=\"oauth-protected-resource\"",
            "<https://api.example.test/openapi/v1.json>; rel=\"service-desc\"; type=\"application/vnd.oai.openapi+json\"",
            "<https://api.example.test/scalar/v1>; rel=\"service-doc\"; type=\"text/html\"",
            "<https://api.example.test/openapi/v1.json>; rel=\"describedby\"; type=\"application/vnd.oai.openapi+json\"",
            "</auth.md>; rel=\"describedby\"; type=\"text/markdown\"",
        ]);
    }

    [Theory]
    [InlineData("POST", "/", StatusCodes.Status200OK)]
    [InlineData("GET", "/.well-known/ai-catalog.json", StatusCodes.Status200OK)]
    [InlineData("GET", "/_framework/blazor.web.js", StatusCodes.Status200OK)]
    [InlineData("GET", "/", StatusCodes.Status500InternalServerError)]
    public async Task InvokeAsync_ForIneligibleResponse_DoesNotAddDiscoveryLinks(string method, string path, int statusCode)
    {
        DefaultHttpContext context = CreateContext(method, path);
        HomepageLinkHeaderMiddleware sut = CreateMiddleware(statusCode);

        await sut.InvokeAsync(context, Options.Create(new ApiUrlOptions
        {
            BaseUrl = new Uri("https://api.example.test"),
        }));

        context.Response.Headers.Should().NotContainKey("Link");
    }

    [Theory]
    [InlineData("/stories/01J00000000000000000000000", "")]
    [InlineData("/read/01J00000000000000000000000", "")]
    [InlineData("/authors/01J00000000000000000000000", "")]
    [InlineData("/stories", "?page=2")]
    public async Task InvokeAsync_ForComponentEndpoint_AddsMarkdownAlternateAndPreservesExistingLinks(string path, string queryString)
    {
        DefaultHttpContext context = CreateContext(HttpMethods.Get, path);
        context.Request.QueryString = new QueryString(queryString);
        context.Response.Headers.Link = "<https://example.test/custom>; rel=\"custom\"";
        context.SetEndpoint(new Endpoint(
            static _ => Task.CompletedTask,
            new EndpointMetadataCollection(new ComponentTypeMetadata(typeof(TestComponent))),
            "component"));

        HomepageLinkHeaderMiddleware sut = CreateMiddleware(StatusCodes.Status200OK);
        await sut.InvokeAsync(context, Options.Create(new ApiUrlOptions
        {
            BaseUrl = new Uri("https://api.example.test"),
        }));

        context.Response.Headers.Link.Should().Contain("<https://example.test/custom>; rel=\"custom\"");
        context.Response.Headers.Link.Should().Contain($"<{path}{queryString}>; rel=\"alternate\"; type=\"text/markdown\"");
    }

    private sealed class TestComponent : ComponentBase;

    private static HomepageLinkHeaderMiddleware CreateMiddleware(int statusCode)
    {
        return new(async context =>
        {
            context.Response.StatusCode = statusCode;
            if (context.Features.Get<IHttpResponseFeature>() is TestHttpResponseFeature feature)
            {
                await feature.FireOnStartingAsync();
            }

            await context.Response.WriteAsync("response");
        });
    }


    private static DefaultHttpContext CreateContext(string method, string path)
    {
        DefaultHttpContext context = new();
        TestHttpResponseFeature responseFeature = new();
        context.Features.Set<IHttpResponseFeature>(responseFeature);
        context.Request.Method = method;
        context.Request.Path = path;
        return context;
    }

    private sealed class TestHttpResponseFeature : IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        public int StatusCode { get; set; } = StatusCodes.Status200OK;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted { get; private set; }

        public void OnStarting(Func<object, Task> callback, object state)
        {
            _onStarting.Add((callback, state));
        }


        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task FireOnStartingAsync()
        {
            if (HasStarted)
            {
                return;
            }


            HasStarted = true;
            for (int i = _onStarting.Count - 1; i >= 0; i--)
            {
                (Func<object, Task>? callback, object? state) = _onStarting[i];
                await callback(state);
            }
        }
    }
}
