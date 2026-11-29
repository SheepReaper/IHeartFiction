using System.Globalization;
using System.Text;

using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes.Swarm;

namespace IHFiction.AppHost.Extensions;

internal static class DockerSwarmExtensions
{
    internal sealed record TraefikServiceDef(int Port = 8080, bool StickyCookie = false);
    internal sealed record TraefikRouterDef(string Entrypoint, string Host, string[]? LimitPrefixes = null);

    extension(Service service)
    {
        public Service WithTraefikLabels(string network, TraefikServiceDef serviceDef, params IEnumerable<TraefikRouterDef> routerDefs)
        {
            service.Deploy ??= new();
            service.Deploy.Labels ??= [];

            string key = $"ihfiction-{service.Name}";
            LabelSpecs labels = service.Deploy.Labels;

            labels["traefik.enable"] = "true";
            labels["traefik.swarm.network"] = network;

            labels[$"traefik.http.services.{key}.loadbalancer.server.port"] = serviceDef.Port.ToString(CultureInfo.InvariantCulture);

            if (serviceDef.StickyCookie)
            {
                labels[$"traefik.http.services.{key}.loadbalancer.sticky.cookie"] = "{}";
            }

            foreach ((int i, TraefikRouterDef? def) in routerDefs.Index())
            {
                string suffix = i == 0 ? "" : $"-{i}";

                StringBuilder ruleBuilder = new($"Host(`{def.Host}`)");

                string prefixes = string.Join(" || ", def.LimitPrefixes?.Select(static p => $"PathPrefix(`{p}`)") ?? []);

                if (!string.IsNullOrWhiteSpace(prefixes))
                {
                    ruleBuilder.Append(CultureInfo.InvariantCulture, $" && ({prefixes})");
                }

                labels[$"traefik.http.routers.{key}{suffix}.entrypoints"] = $"{def.Entrypoint}";
                labels[$"traefik.http.routers.{key}{suffix}.service"] = $"{key}";
                labels[$"traefik.http.routers.{key}{suffix}.rule"] = ruleBuilder.ToString();
            }

            return service;
        }

        public Service AddGracefulUpdate()
        {
            service.Deploy ??= new();
            service.Deploy.UpdateConfig = new()
            {
                Parallelism = 1,
                Delay = "10s",
                Monitor = "60s",
                Order = "start-first",
                FailureAction = "rollback"
            };

            return service;
        }
    }
}
