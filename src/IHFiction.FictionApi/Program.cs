using IHFiction.Data.Contexts;
using IHFiction.FictionApi.Extensions;
using IHFiction.ServiceDefaults;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

[assembly: DbContext(typeof(FictionDbContext))]

static bool IsBuildEnvironment()
{
    return Environment.CommandLine.Contains("GetDocument.Insider", StringComparison.OrdinalIgnoreCase);
}


WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);

// Slim builder disables https support, add it back in development
if (builder.Environment.IsDevelopment())
{
    builder.WebHost.UseKestrelHttpsConfiguration();
}


TimeProvider dateTime = TimeProvider.System;
bool isBuildEnv = IsBuildEnvironment();

// Add Aspire service defaults (must be first)
builder.AddServiceDefaults();
builder.AddTrustedProxyForwarding();

// Add feature-based service registrations
builder.AddCoreApiServices(dateTime);
builder.AddPersistenceServices(dateTime, isBuildEnv);
builder.AddMessagingServices(isBuildEnv);
builder.AddSecurityServices(isBuildEnv);
builder.Services.AddOpenApiWithAuth(OpenIdConnectDefaults.AuthenticationScheme);
builder.AddApplicationServices();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline
app.UseFictionApiPipeline();

await app.RunAsync();
