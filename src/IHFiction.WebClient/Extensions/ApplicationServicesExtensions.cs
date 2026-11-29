using IHFiction.SharedWeb;
using IHFiction.SharedWeb.Features.AccountManagement;
using IHFiction.SharedWeb.Features.Administration;
using IHFiction.SharedWeb.Features.Authoring;
using IHFiction.SharedWeb.Features.Discovery;
using IHFiction.SharedWeb.Features.Following;
using IHFiction.SharedWeb.Features.Reading;
using IHFiction.SharedWeb.Services;
using IHFiction.WebClient.Infrastructure;

using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace IHFiction.WebClient.Extensions;

internal static class ApplicationServicesExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        public IHostApplicationBuilder AddApplicationServices()
        {
            // UI & Blazor services
            // HACK: Increase the maximum message size to handle large pastes in the content editor
            // This should be revisited to use chunking from the client side
            builder.Services.AddRazorComponents()
                .RegisterPersistentService<VisitorContext>(RenderMode.InteractiveServer)
                .AddInteractiveServerComponents()
                .AddHubOptions(static options =>


                    options.MaximumReceiveMessageSize = 10 * 1024 * 1024);

            // Browser storage & client state
            builder.Services.AddScoped<VisitorContext>();
            builder.Services.AddWebRateLimiting(builder.Configuration);
            builder.Services.AddOpenTelemetry().WithMetrics(static metrics => metrics.AddMeter(WebRateLimitingExtensions.MeterName));
            builder.Services.AddScoped<ProtectedLocalStorage>();
            builder.Services.AddScoped<BrowserProtectedStorageService>();
            builder.Services.AddScoped<DeviceIdentityService>();
            builder.Services.AddScoped<ReadTrackingService>();
            builder.Services.AddScoped<ReaderProgressService>();
            builder.Services.AddScoped<ThemeService>();
            builder.Services.AddScoped<ViewPreferencesService>();
            builder.Services.AddScoped<StoryEditorService>();
            builder.Services.AddScoped<MetadataUrlService>();
            builder.Services.AddScoped<LoaderService>();
            builder.Services.AddScoped<TagLandingRequestContext>();

            // API HTTP Client & handlers
            builder.Services.AddTransient<AuthenticationHandler>();
            builder.Services.AddTransient<VisitorIdentityHandler>();
            builder.Services.AddHttpClient(FictionApiTransport.Name, static client =>
                client.BaseAddress = new("https+http://fiction"));
            builder.Services.AddHttpClient(FictionApiHealthCheck.ClientName, static client =>
                client.BaseAddress = new("https+http://fiction"));

            builder.Services.AddHealthChecks()
                .AddCheck<FictionApiHealthCheck>(FictionApiHealthCheck.Name, HealthStatus.Unhealthy, ["ready"]);
            builder.Services.AddScoped<FictionApiTransport>();
            builder.Services.AddScoped(static services => new FictionApiClient(services.GetRequiredService<FictionApiTransport>().Client));

            builder.Services.AddTransient<IFictionApiClient>(static services => services.GetRequiredService<FictionApiClient>());

            // Application facade services
            builder.Services.AddTransient<AccountService>();
            builder.Services.AddTransient<AdminService>();
            builder.Services.AddTransient<AuthorService>();
            builder.Services.AddTransient<BookService>();
            builder.Services.AddTransient<ChapterService>();
            builder.Services.AddTransient<NotificationService>();
            builder.Services.AddTransient<StoryService>();
            builder.Services.AddTransient<StoryDiscoveryService>();
            builder.Services.AddTransient<WorkPublishingService>();
            builder.Services.AddTransient<AuthorWorkspaceService>();
            builder.Services.AddTransient<TagService>();
            builder.Services.AddTransient<WorkService>();
            builder.Services.AddTransient<IPublishedWorkReader, WorkService>();
            builder.Services.AddTransient<MarkdownReaderService>();

            return builder;
        }
    }

}
