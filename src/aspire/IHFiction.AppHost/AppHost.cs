#pragma warning disable ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

// Windows resolves "localhost" to both ::1 and 127.0.0.1, but container ports are published
// on 127.0.0.1 only. Force IPv4-only resolution so this process's own resource health checks
// (Redis, Keycloak, HTTP probes) don't fail by connecting to ::1 first. Must be set before any

using Aspire.Hosting.Dotnet;

using IHFiction.AppHost.Extensions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
// DNS resolution/connection happens in this process.
if (OperatingSystem.IsWindows())
{
    Environment.SetEnvironmentVariable("DOTNET_SYSTEM_NET_DISABLEIPV6", "1");
}


IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

IResourceBuilder<PostgresServerResource> postgres = builder.AddPostgres("postgres")
    .WithImageTag("18.4-trixie")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithPgWeb(static options => options
        .WithHostPort(8081));

IResourceBuilder<MongoDBServerResource> mongo = builder.AddMongoDB("mongo")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithMongoExpress(static options => options
        .WithLifetime(ContainerLifetime.Persistent));

IResourceBuilder<RedisResource> redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

IResourceBuilder<MongoDBDatabaseResource> storiesDb = mongo.AddDatabase("stories-db");

IResourceBuilder<PostgresDatabaseResource> fictionDb = postgres.AddDatabase("fiction-db");

IResourceBuilder<KeycloakResource> keycloak = builder.AddKeycloak("keycloak", 8080)
    .WithLifetime(ContainerLifetime.Persistent);

IResourceBuilder<DotnetProjectResource> migrations = builder.AddDotnetProject("migrations", "../IHFiction.MigrationService/IHFiction.MigrationService.csproj")
    .WithReference(fictionDb)
    .WithReference(storiesDb)
    .WaitFor(postgres)
    .WaitFor(storiesDb);

IResourceBuilder<DotnetProjectResource> fictionApi = builder.AddDotnetProject("fiction", "../../IHFiction.FictionApi/IHFiction.FictionApi.csproj")
    .WithDockerfileBaseImage(runtimeImage: "mcr.microsoft.com/dotnet/aspnet:11.0-alpine")
    .WithReference(keycloak)
    .WithReference(fictionDb)
    .WithReference(redis)
    .WithReference(storiesDb)
    .WaitFor(redis)
    .WaitFor(storiesDb)
    .WaitFor(fictionDb)
    .WithHttpProbe(ProbeType.Liveness, "/alive", endpointName: "http")
    .WithHttpProbe(ProbeType.Readiness, "/health", endpointName: "http")
    .WithReplicas(builder.Configuration.GetValue("Containers:Api:ReplicaCount", 1));

IResourceBuilder<DotnetProjectResource> webClient = builder.AddDotnetProject("web", "../../IHFiction.WebClient/IHFiction.WebClient.csproj")
    .WithDockerfileBaseImage(runtimeImage: "mcr.microsoft.com/dotnet/aspnet:11.0-alpine")
    .WithHttpProbe(ProbeType.Liveness, "/alive", endpointName: "http")
    .WithHttpProbe(ProbeType.Readiness, "/health", endpointName: "http")
    .WithReference(fictionApi) // API transport uses service discovery; ApiBaseUrl is only its public identity
    .WithReference(fictionDb) // Blazor server-side uses db directly via service discovery
    .WithReference(keycloak) // Blazor server-side uses Keycloak directly via service discovery
    .WithReplicas(builder.Configuration.GetValue("Containers:WebClient:ReplicaCount", 1));

if (!builder.Environment.IsProduction())
{
    // Production consumes pre-provisioned Swarm secret files. Keep local keys out of its parameter graph.
    VapidKeysDefaultProvider vapid = new();
    IResourceBuilder<ParameterResource> agentSigningKey = builder.AddParameter("AgentAuthSigningKeyPem", AgentSigningKeyDefaultProvider.Default, secret: true, persist: true);
    IResourceBuilder<ParameterResource> vapidPrivKey = builder.AddParameter("VapidPrivKey", vapid.DefaultPrivKey, secret: true, persist: true);
    IResourceBuilder<ParameterResource> vapidPubKey = builder.AddParameter("VapidPubKey", vapid.DefaultPubKey, secret: true, persist: true);

    fictionApi
        .WithEnvironment("WebPush__PrivateKey", vapidPrivKey)
        .WithEnvironment("WebPush__PublicKey", vapidPubKey)
        .WithEnvironment("AgentAuth__SigningKeyPem", agentSigningKey);
    webClient.WithEnvironment("WebPush__PublicKey", vapidPubKey);
}

if (builder.Environment.IsDevelopment())
{
    IResourceBuilder<ParameterResource> keycloakClientSecret = builder.AddParameter("ApiOidcClientSecret", secret: true);
    IResourceBuilder<ParameterResource> keycloakAdminClientSecret = builder.AddParameter("ApiKeycloakAdminClientSecret", secret: true);

    postgres.WithDataVolume("pg18-final-20260804-115347-postgres-data");

    mongo.WithDataVolume("mongo-data");

    redis.WithDataVolume("redis-data");

    keycloak.WithDataVolume("keycloak-data")
        .WithRealmImport("../../../config/fiction-realm.json");

    fictionApi.WithEnvironment("KeycloakAdminClientOptions__AuthClientSecret", keycloakAdminClientSecret);
    webClient.WithEnvironment("Authentication__Schemes__Keycloak__ClientSecret", keycloakClientSecret);

    migrations
        .WithExplicitStart();
}

if (!builder.Environment.IsDevelopment())
{
    fictionApi
        .WaitForCompletion(migrations);

    webClient
        .WaitFor(fictionApi)
        .WaitFor(keycloak);
}

if (builder.Environment.IsProduction())
{
    IResourceBuilder<ParameterResource> registryUri = builder.AddParameter("RegistryUri");
    IResourceBuilder<ParameterResource> repository = builder.AddParameter("Repository");

    IResourceBuilder<ContainerRegistryResource> registry = builder.AddContainerRegistry("registry", registryUri, repository);
    IResourceBuilder<CloudflareTunnelResource> cfTunnel = builder.AddCloudflareTunnel("ihfiction-tunnel");

    cfTunnel.PublishAsDockerComposeService(static (resource, service) => service.Name = resource.Name);

    builder.ConfigureSwarmCompose();

    postgres.ConfigureForSwarm();
    mongo.ConfigureForSwarm();
    redis.ConfigureForSwarm();

    keycloak.ConfigureForSwarm()
        .WithCloudflareTunnel(cfTunnel, hostname: "auth.iheartfiction.net", endpointName: "http");

    migrations
        .WithContainerRegistry(registry)
        .ConfigureMigrationsForSwarm();

    fictionApi
        .WithContainerRegistry(registry)
        .ConfigureFictionApiForSwarm()
        .WithWatchdog(restartOnFailure: true)
        .WithCloudflareTunnel(cfTunnel, hostname: "api.iheartfiction.net", endpointName: "http");

    webClient
        .WithContainerRegistry(registry)
        .ConfigureWebClientForSwarm()
        .WithWatchdog(restartOnFailure: true)
        .WithCloudflareTunnel(cfTunnel, hostname: "iheartfiction.net", endpointName: "http");
}

await builder.Build().RunAsync();
