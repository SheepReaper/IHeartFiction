using System.Net;

using IHFiction.SharedWeb.Extensions;
using IHFiction.SharedWeb.Infrastructure;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.UnitTests.SharedWeb;

public sealed class LogoutAntiforgeryTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Logout_RequiresPostAndValidAntiforgeryToken(string environment)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration["AllowedHosts"] = "*";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAntiforgery();
        builder.Services.AddSingleton<CookieOidcRefresher>();
        builder.Services.AddAuthentication().AddCookie("cookie").AddCookie("oidc");

        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAntiforgery();
        app.MapGroup("authentication").MapLoginAndLogout("cookie", "oidc");
        app.MapGet("/token", static (HttpContext context, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        await app.StartAsync(TestContext.Current.CancellationToken);

        string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using HttpClientHandler handler = new() { AllowAutoRedirect = false };
        using HttpClient client = new(handler) { BaseAddress = new Uri(address) };
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        using HttpResponseMessage get = await client.GetAsync("/authentication/logout", cancellationToken);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, get.StatusCode);

        using HttpResponseMessage missing = await client.PostAsync("/authentication/logout", new FormUrlEncodedContent([]), cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        string token = await client.GetStringAsync("/token", cancellationToken);
        using HttpClientHandler otherHandler = new() { AllowAutoRedirect = false };
        using HttpClient otherClient = new(otherHandler) { BaseAddress = new Uri(address) };
        using HttpResponseMessage wrongCookie = await otherClient.PostAsync("/authentication/logout", new FormUrlEncodedContent(
            [new KeyValuePair<string, string>("__RequestVerificationToken", token)]), cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, wrongCookie.StatusCode);

        using HttpResponseMessage invalid = await client.PostAsync("/authentication/logout", new FormUrlEncodedContent(
            [new KeyValuePair<string, string>("__RequestVerificationToken", "invalid")]), cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using HttpResponseMessage valid = await client.PostAsync("/authentication/logout", new FormUrlEncodedContent(
            [new KeyValuePair<string, string>("__RequestVerificationToken", token)]), cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
        Assert.Equal("/", valid.Headers.Location?.OriginalString);
        Assert.Contains(valid.Headers.GetValues("Set-Cookie"), static value => value.Contains(".AspNetCore.cookie=;", StringComparison.Ordinal));

        foreach (string? destination in new[] { "/stories?q=Ghost&sort=title", "https://evil.test/" })
        {
            using HttpResponseMessage response = await client.PostAsync("/authentication/logout", new FormUrlEncodedContent(
                [new("__RequestVerificationToken", token), new("returnUrl", destination)]), cancellationToken);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(destination.StartsWith('/') ? destination : "/", response.Headers.Location?.OriginalString);
        }
    }

    [Fact]
    public async Task RegisterAndLogin_ChallengeEndpointsReturnRedirect()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = "*";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAntiforgery();
        builder.Services.AddSingleton<CookieOidcRefresher>();
        builder.Services.AddAuthentication(static options =>
        {
            options.DefaultScheme = "cookie";
            options.DefaultChallengeScheme = "oidc";
        })
        .AddCookie("cookie")
        .AddCookie("oidc", static options => options.LoginPath = "/challenge-target");

        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.MapGroup("authentication").MapLoginAndLogout("cookie", "oidc");
        await app.StartAsync(TestContext.Current.CancellationToken);

        string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using HttpClientHandler handler = new() { AllowAutoRedirect = false };
        using HttpClient client = new(handler) { BaseAddress = new Uri(address) };
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        using HttpResponseMessage loginResponse = await client.GetAsync("/authentication/login", cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        using HttpResponseMessage registerResponse = await client.GetAsync("/authentication/register", cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, registerResponse.StatusCode);
    }
}
