using IHFiction.ServiceDefaults;
using IHFiction.WebClient.Extensions;
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add Aspire service defaults (must be first)
builder.AddServiceDefaults();
builder.AddTrustedProxyForwarding();

// Add feature-based service registrations
builder.AddCoreWebServices();
builder.AddPersistenceServices();
builder.AddSecurityServices();
builder.AddApplicationServices();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline
app.UseWebClientPipeline(builder.Configuration);

await app.RunAsync();

