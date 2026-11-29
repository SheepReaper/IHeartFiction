#pragma warning disable ASPIREPIPELINES003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
#pragma warning disable ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Publishing;

using Microsoft.Extensions.Configuration;

using static IHFiction.AppHost.Extensions.DockerSwarmExtensions;

namespace IHFiction.AppHost.Extensions;

internal static class ProductionConfigExtensions
{
    extension<TResource>(IResourceBuilder<TResource> builder) where TResource : IComputeResource
    {
        public IResourceBuilder<TResource> WithCommonOptions(
    )
        {
            return builder
            .WithRemoteImageTag("latest")
            .WithContainerBuildOptions(static context =>
            {
                context.ImageFormat = ContainerImageFormat.Oci;
                context.TargetPlatform = ContainerTargetPlatform.LinuxArm64;
            });
        }
    }

    private const string AdminNetwork = "t3_proxy";
    private const string ContainerNetwork = "containers";
    private const string DataPath = "/mnt/swarm/data/ihfiction";
    private const string SecretsPath = "/mnt/swarm/config/ihfiction/secrets";
    private static readonly string[] DisabledSocketProxyCategories = ["AUTH", "BUILD", "COMMIT", "CONFIGS", "CONTAINERS", "DISTRIBUTION", "EVENTS", "EXEC", "IMAGES", "NETWORKS", "NODES", "PLUGINS", "SECRETS", "SESSION", "SWARM", "SYSTEM", "TASKS", "VOLUMES"];

    extension(IDistributedApplicationBuilder builder)
    {
        public IResourceBuilder<DockerComposeEnvironmentResource> ConfigureSwarmCompose()
        {
            const string controlNetwork = "ihfiction-watchdog-control";
            const string proxyName = "ihfiction-watchdog-socket-proxy";
            builder.AddContainer(proxyName, "lscr.io/linuxserver/socket-proxy:latest")
                .PublishAsDockerComposeService((_, service) =>
                {
                    service.Environment["SERVICES"] = "1";
                    service.Environment["POST"] = "1";
                    foreach (string category in DisabledSocketProxyCategories)
                    {
                        service.Environment[category] = "0";
                    }


                    service.Networks = [controlNetwork];
                    service.Volumes = [new() { Name = "docker-socket", Type = "bind", Source = "/var/run/docker.sock", Target = "/var/run/docker.sock", ReadOnly = true }];
                    service.Deploy = new() { Replicas = 1, Placement = new() { Constraints = ["node.role == manager"] } };
                });
            builder.AddWatchdog("ihfiction-watchdog", "golang:1.24-alpine", $"tcp://{proxyName}:2375", "ihfiction")
                .PublishAsDockerComposeService((_, service) =>
                {
                    service.Networks = [ContainerNetwork, controlNetwork];
                    service.Deploy = new() { Replicas = 1, Placement = new() { Constraints = ["node.role == manager"] } };
                });

            return builder
            .AddDockerComposeEnvironment("internal")
            .WithDashboard(dash => dash
                .WithForwardedHeaders()
                .PublishAsDockerComposeService((_, service) =>
                {
                    service.Networks.Add(AdminNetwork);

                    service.AddVolume(new()
                    {
                        Name = "dashboard-data",
                        Type = "bind",
                        Source = $"{DataPath}/dashboard",
                        Target = "/home/app/.aspnet/DataProtection-Keys"
                    });

                    service.Environment["ASPIRE_DASHBOARD_FILE_CONFIG_DIRECTORY"] = "/run/secrets";
                    service.Environment["ASPIRE_DASHBOARD_FORWARDEDHEADERS_ENABLED"] = "true";
                    service.Environment["DASHBOARD__OTLP__AUTHMODE"] = "ApiKey";

                    service.Secrets.Add(new() { Source = "Dashboard__Otlp__PrimaryApiKey" });

                    if (builder.Configuration["AdminEntrypoint"] is string adminEntryPoint
                        && builder.Configuration["DashboardDomain"] is string dashboardDomain)
                    {

                        service.WithTraefikLabels(
                            AdminNetwork,
                            new(18888),
                            new TraefikRouterDef(adminEntryPoint, dashboardDomain));
                    }

                }))
            .ConfigureComposeFile(file =>
            {
                file.AddNetwork(new() { Name = controlNetwork, Internal = true });
                file.AddNetwork(new()
                {
                    Name = AdminNetwork,
                    External = true
                })
                .AddNetwork(new()
                {
                    Name = ContainerNetwork,
                    Internal = false
                });

                file.Secrets.Add("keycloak-conf", new() { File = $"{SecretsPath}/keycloak.conf" });
                file.Secrets.Add("cloudflared-tunnel-token", new() { File = $"{SecretsPath}/cloudflared-tunnel-token.secret" });
                file.Secrets.Add("mongodb-root-pass", new() { File = $"{SecretsPath}/mongodb-root-pass.secret" });
                file.Secrets.Add("postgres-pass", new() { File = $"{SecretsPath}/postgres-pass.secret" });
                file.Secrets.Add("redis-pass", new() { File = $"{SecretsPath}/redis-pass.secret" });

                file.Secrets.Add("ConnectionStrings__fiction-db", new() { File = $"{SecretsPath}/conn-fiction-db.secret" });
                file.Secrets.Add("ConnectionStrings__redis", new() { File = $"{SecretsPath}/conn-redis.secret" });
                file.Secrets.Add("ConnectionStrings__stories-db", new() { File = $"{SecretsPath}/conn-stories-db.secret" });

                file.Secrets.Add("Authentication__Schemes__Keycloak__ClientSecret", new() { File = $"{SecretsPath}/keycloak-frontend-client.secret" });
                file.Secrets.Add("KeycloakAdminClientOptions__AuthClientSecret", new() { File = $"{SecretsPath}/keycloak-admin-client.secret" });
                file.Secrets.Add("AgentAuth__SigningKeyPem", new() { File = $"{SecretsPath}/agent-auth-signing-key.secret" });

                file.Secrets.Add("WebPush__PrivateKey", new() { File = $"{SecretsPath}/vapid-private-key.secret" });
                file.Secrets.Add("WebPush__PublicKey", new() { File = $"{SecretsPath}/vapid-public-key.secret" });

                file.Secrets.Add("Dashboard__Otlp__PrimaryApiKey", new() { File = $"{SecretsPath}/otlp-api-key.secret" });

                Service tunnel = file.Services["ihfiction-tunnel"];
                tunnel.Environment.Remove("TUNNEL_TOKEN");
                tunnel.Command.Add("--token-file");
                tunnel.Command.Add("/run/secrets/cloudflared-tunnel-token");
                tunnel.Secrets.Add(new() { Source = "cloudflared-tunnel-token" });
                tunnel.Deploy ??= new();
                tunnel.Deploy.Replicas = 2;
                tunnel.AddGracefulUpdate();

                // Cleanup noise for swarm spec
                foreach ((string _, Service? service) in file.Services)
                {
                    service.DependsOn.Clear(); // BUG: long-format of depends on is incompatible with swarm parser, and it's ignored anyways when short-form
                    service.Expose = []; // Expose is ignored in swarm
                    service.Restart = null; // Container restart policy is ignored in swarm
                    SwarmEnvironment.ValidateNoInterpolation(service.Name, service.Environment);
                }
            })
            .WithProperties(props => props.DefaultNetworkName = ContainerNetwork)
            // Swarm does not load .env. Required values are resolved literals or mounted secret files.
            .ConfigureEnvFile(file => file.Clear());
        }
    }

    extension(IResourceBuilder<PostgresServerResource> builder)
    {
        public IResourceBuilder<PostgresServerResource> ConfigureForSwarm()
        {
            return builder
            .WithDockerHealthcheck(["CMD", "pg_isready", "-U", "postgres"])
            .PublishAsDockerComposeService(static (_, service) =>
            {
                // Using secrets for postgres password
                service.Environment.Remove("POSTGRES_PASSWORD");
                service.Environment["POSTGRES_PASSWORD_FILE"] = "/run/secrets/postgres-pass";

                service.Secrets.Add(new() { Source = "postgres-pass" });

                service.AddVolume(new()
                {
                    Name = "postgres-data",
                    Type = "bind",
                    Source = $"{DataPath}/postgres18-20260804-003207",
                    Target = "/var/lib/postgresql",
                    ReadOnly = false
                });
            });
        }
    }

    extension(IResourceBuilder<MongoDBServerResource> builder)
    {
        public IResourceBuilder<MongoDBServerResource> ConfigureForSwarm()
        {
            return builder
            .WithDockerHealthcheck(["CMD", "mongosh", "--eval", "db.adminCommand('ping')"])
            .PublishAsDockerComposeService(static (_, service) =>
            {
                // Using secrets for root password
                service.Environment.Remove("MONGO_INITDB_ROOT_PASSWORD");
                service.Environment["MONGO_INITDB_ROOT_PASSWORD_FILE"] = "/run/secrets/mongodb-root-pass";

                service.Secrets.Add(new() { Source = "mongodb-root-pass" });

                service.AddVolume(new()
                {
                    Name = "mongodb-data",
                    Type = "bind",
                    Source = $"{DataPath}/mongo",
                    Target = "/data/db"
                });
            });
        }
    }

    extension(IResourceBuilder<RedisResource> builder)
    {
        public IResourceBuilder<RedisResource> ConfigureForSwarm()
        {
            return builder
            .WithDockerHealthcheck(["CMD-SHELL", "redis-cli -a \"$$(cat /run/secrets/redis-pass)\" ping"])
            .PublishAsDockerComposeService(static (_, service) =>
            {
                service.Environment.Remove("REDIS_PASSWORD");
                service.Command = ["-c", "redis-server --requirepass \"$$(cat /run/secrets/redis-pass)\""];
                service.Secrets.Add(new() { Source = "redis-pass" });

                service.AddVolume(new()
                {
                    Name = "redis-data",
                    Type = "bind",
                    Source = $"{DataPath}/redis",
                    Target = "/data"
                });
            });
        }
    }

    extension(IResourceBuilder<KeycloakResource> builder)
    {
        public IResourceBuilder<KeycloakResource> ConfigureForSwarm()
        {
            return builder
            .WithEndpoint("http", e => e.TargetPort = 8080)
            .WithDockerHealthcheck(
                ["CMD-SHELL", "{ printf 'HEAD /health/ready HTTP/1.0\r\n\r\n' >&0; grep 'HTTP/1.0 200'; } 0<>/dev/tcp/localhost/9000"],
                options => options.StartPeriodSeconds = 600)
            .PublishAsDockerComposeService((_, service) =>
            {
                // Using conf file
                service.Environment.Remove("KC_BOOTSTRAP_ADMIN_PASSWORD");

                service.Environment["JAVA_OPTS_APPEND"] = "-Djgroups.bind.address=match-interface:eth2";

                service.Secrets.Add(new() { Source = "keycloak-conf", Target = "/opt/keycloak/conf/keycloak.conf", Mode = 0444 });

                service.Command = ["start"];
                service.Deploy ??= new();
                service.Deploy.Replicas = 1; // Keycloak resource builder doesn't support ReplicaAnnotation yet

                ConfigurationManager config = builder.ApplicationBuilder.Configuration;

                if (config["AdminEntrypoint"] is string adminEntryPoint
                    && config["KeycloakDomain"] is string keycloakDomain)
                {
                    service.WithTraefikLabels(
                        AdminNetwork,
                        new(8080, true),
                        new TraefikRouterDef(adminEntryPoint, keycloakDomain));
                }

            });
        }
    }

    extension(IResourceBuilder<DotnetProjectResource> builder)
    {
        public IResourceBuilder<DotnetProjectResource> ConfigureMigrationsForSwarm()
        {
            return builder
            .WithCommonOptions()
            .PublishAsDockerComposeService((res, service) =>
            {
                // Using secrets for connection strings
                SwarmEnvironment.RemoveConnectionVariables(service.Environment, "fiction-db", "stories-db");
                service.Environment["SecretsPath"] = builder.ApplicationBuilder.Configuration["SecretsPath"] ?? "/run/secrets";

                service.Secrets.Add(new() { Source = "ConnectionStrings__fiction-db" });
                service.Secrets.Add(new() { Source = "ConnectionStrings__stories-db" });
                service.Secrets.Add(new() { Source = "Dashboard__Otlp__PrimaryApiKey" });

                service.Deploy ??= new();
                // service.Deploy.Mode = "replicated-job"; // Swarm bug, just keeps restarting, so do 0 and then manual
                service.Deploy.Replicas = 0; // Replicated jobs run globally until this many successful completions
                service.Deploy.RestartPolicy = new()
                {
                    Condition = "none",
                    Delay = "120s",
                    MaxAttempts = 1,
                    Window = "60s"
                };

                if (builder.Resource.TryGetLastAnnotation<ContainerRegistryReferenceAnnotation>(out ContainerRegistryReferenceAnnotation? reference))
                {
                    service.Image = $"{reference.ToRegistryStringAsync().GetAwaiter().GetResult()}/{res.Name}:latest";
                }

            });
        }


        public IResourceBuilder<DotnetProjectResource> ConfigureFictionApiForSwarm()
        {
            return builder
            .WithCommonOptions()
            .WithDockerHealthcheck(configureOptions: options =>
            {
                options.IntervalSeconds = 15;
                options.TimeoutSeconds = 5;
                options.StartPeriodSeconds = 300;
                options.Retries = 3;
            })
            .WithEndpoint("http", e => e.TargetPort = 8080)
            .PublishAsDockerComposeService((res, service) =>
            {
                // Using secrets for connection strings
                SwarmEnvironment.RemoveConnectionVariables(service.Environment, "fiction-db", "stories-db", "redis");
                service.Environment.Remove("WebPush__PrivateKey");
                service.Environment.Remove("WebPush__PublicKey");
                service.Environment.Remove("AgentAuth__SigningKeyPem");

                ConfigurationManager config = builder.ApplicationBuilder.Configuration;

                service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED");
                service.Environment.Remove("DOTNET_FORWARDEDHEADERS_ENABLED");

                string allowedHosts = config["Api:AllowedHosts"] ?? "api.iheartfiction.net;localhost;fiction";
                if (!allowedHosts.Contains("fiction", StringComparison.OrdinalIgnoreCase))
                {
                    allowedHosts = $"{allowedHosts.TrimEnd(';')};fiction";
                }


                service.Environment["AllowedHosts"] = allowedHosts;

                if (config["Api:AllowedOrigins"] is string allowedOrigins)
                {
                    service.Environment["AllowedOrigins"] = allowedOrigins;
                }


                if (config["Api:BaseUrl"] is string baseUrl)
                {
                    service.Environment["BaseUrl"] = baseUrl;
                }


                if (config["OidcAuthority"] is string authority)
                {
                    service.Environment["OidcAuthority"] = authority;
                }


                service.Environment["SecretsPath"] = config["SecretsPath"] ?? "/run/secrets";

                service.Environment["TrustedProxies"] = config["Api:TrustedProxies"]
                    ?? throw new InvalidOperationException("Api:TrustedProxies is required for production publication.");

                service.Deploy ??= new();

                // BUG: This should be set automatically via ReplicaAnnotation
                service.Deploy.Replicas = res.GetReplicaCount();
                service.AddGracefulUpdate();

                service.Secrets.Add(new() { Source = "ConnectionStrings__fiction-db" });
                service.Secrets.Add(new() { Source = "ConnectionStrings__redis" });
                service.Secrets.Add(new() { Source = "ConnectionStrings__stories-db" });
                service.Secrets.Add(new() { Source = "Dashboard__Otlp__PrimaryApiKey" });
                service.Secrets.Add(new() { Source = "KeycloakAdminClientOptions__AuthClientSecret" });
                service.Secrets.Add(new() { Source = "AgentAuth__SigningKeyPem" });
                service.Secrets.Add(new() { Source = "WebPush__PrivateKey" });
                service.Secrets.Add(new() { Source = "WebPush__PublicKey" });

                if (builder.Resource.TryGetLastAnnotation<ContainerRegistryReferenceAnnotation>(out ContainerRegistryReferenceAnnotation? reference))
                {
                    service.Image = $"{reference.ToRegistryStringAsync().GetAwaiter().GetResult()}/{res.Name}:latest";
                }

            });
        }


        public IResourceBuilder<DotnetProjectResource> ConfigureWebClientForSwarm()
        {
            return builder
            .WithCommonOptions()
            .WithDockerHealthcheck(configureOptions: options =>
            {
                options.IntervalSeconds = 15;
                options.TimeoutSeconds = 5;
                options.StartPeriodSeconds = 300;
                options.Retries = 3;
            })
            .WithEndpoint("http", e => e.TargetPort = 8080)
            .PublishAsDockerComposeService((res, service) =>
            {
                SwarmEnvironment.RemoveConnectionVariables(service.Environment, "fiction-db");
                service.Environment.Remove("FICTION_HTTPS");
                service.Environment.Remove("WebPush__PublicKey");

                ConfigurationManager config = builder.ApplicationBuilder.Configuration;

                service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED");
                service.Environment.Remove("DOTNET_FORWARDEDHEADERS_ENABLED");

                string allowedHosts = config["WebClient:AllowedHosts"] ?? "iheartfiction.net;localhost;web";
                if (!allowedHosts.Contains("web", StringComparison.OrdinalIgnoreCase))
                {
                    allowedHosts = $"{allowedHosts.TrimEnd(';')};web";
                }


                service.Environment["AllowedHosts"] = allowedHosts;

                if (config["WebClient:BaseUrl"] is string baseUrl)
                {
                    service.Environment["BaseUrl"] = baseUrl;
                }


                if (config["Api:BaseUrl"] is string apiBaseUrl)
                {
                    service.Environment["ApiBaseUrl"] = apiBaseUrl;
                }


                if (config["OidcAuthority"] is string authority)
                {
                    service.Environment["OidcAuthority"] = authority;
                }


                service.Environment["SecretsPath"] = config["SecretsPath"] ?? "/run/secrets";

                service.Environment["TrustedProxies"] = config["WebClient:TrustedProxies"]
                    ?? throw new InvalidOperationException("WebClient:TrustedProxies is required for production publication.");

                service.Deploy ??= new();

                // BUG: This should be set automatically via ReplicaAnnotation
                service.Deploy.Replicas = res.GetReplicaCount();
                service.AddGracefulUpdate();

                service.Secrets.Add(new() { Source = "Authentication__Schemes__Keycloak__ClientSecret" });
                service.Secrets.Add(new() { Source = "ConnectionStrings__fiction-db" });
                service.Secrets.Add(new() { Source = "Dashboard__Otlp__PrimaryApiKey" });
                service.Secrets.Add(new() { Source = "WebPush__PublicKey" });

                if (builder.Resource.TryGetLastAnnotation<ContainerRegistryReferenceAnnotation>(out ContainerRegistryReferenceAnnotation? reference))
                {

                    service.Image = $"{reference.ToRegistryStringAsync().GetAwaiter().GetResult()}/{res.Name}:latest";
                }

            });
        }
    }
}
