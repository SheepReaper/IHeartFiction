#pragma warning disable ASPIREPROBES001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

using System.Globalization;
using System.Text;

using Aspire.Hosting.Docker.Resources.ComposeNodes;

using Humanizer;

namespace IHFiction.AppHost.Extensions;

internal static class DockerComposeExtensions
{
    extension<TResource>(IResourceBuilder<TResource> builder) where TResource : IComputeResource, IResourceWithProbes
    {
        public IResourceBuilder<TResource> WithDockerHealthcheck(
        IResourceBuilder<ParameterResource>? portParameter = null,
        Action<DockerHealthcheckOptions>? configureOptions = null
    )
        {
            return builder.WithDockerHealthcheck(WellKnownTests.Wget, portParameter, configureOptions);
        }

        public IResourceBuilder<TResource> WithDockerHealthcheck(
            IEnumerable<string> test,
            Action<DockerHealthcheckOptions>? configureOptions = null
        )
        {
            return builder.PublishAsDockerComposeService((_, node) =>
            node.SetHealthcheck(test, new DockerHealthcheckOptions(configureOptions)));
        }

        public IResourceBuilder<TResource> WithDockerHealthcheck(
            WellKnownTests type,
            IResourceBuilder<ParameterResource>? portParameter = null,
            Action<DockerHealthcheckOptions>? configureOptions = null
        )
        {
            return builder.PublishAsDockerComposeService(async (sr, node) =>
        {
            if (builder.Resource.Annotations.OfType<EndpointProbeAnnotation>().FirstOrDefault(p => p.Type == ProbeType.Liveness) is not
                { } probe)
            {
                throw new DistributedApplicationException($"Resource '{builder.Resource.Name}' does not have a liveness probe annotation.");
            }

            portParameter ??= builder.ApplicationBuilder.AddParameter(
                name: $"{builder.Resource.Name}_healthcheck_port".Pascalize(),
                valueGetter: () => probe.EndpointReference.TargetPort?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);

            string scheme = probe.EndpointReference.Scheme;

            string? port = await portParameter.Resource.GetValueAsync(CancellationToken.None);

            if (string.IsNullOrWhiteSpace(port))
            {
                port = new ParameterResource($"{builder.Resource.Name}-healthcheck-port", (_) => string.Empty).AsEnvironmentPlaceholder(sr);
            }

            string path = probe.Path;

            string[] test = type switch
            {
                WellKnownTests.NetCat => ["CMD", "nc", "-z", "localhost", port],
                WellKnownTests.Wget => ["CMD", "wget", "--spider", "-q", $"{scheme}://localhost:{port}{path}"],
                WellKnownTests.Curl => ["CMD", "curl", "-f", $"{scheme}://localhost:{port}{path}"],
                _ => throw new DistributedApplicationException($"Unsupported healthcheck test type: {type}")
            };

            DockerHealthcheckOptions options = probe.ToDockerHealthcheckOptions();

            configureOptions?.Invoke(options);

            node.SetHealthcheck(test, options);
        });
        }
    }

    extension(Service serviceNode)
    {
        private void SetHealthcheck(
        IEnumerable<string> test,
        DockerHealthcheckOptions options
    )
        {
            (int? intervalSeconds, int? timeoutSeconds, int? startPeriodSeconds, int? retries, int? _) = options;

            serviceNode.Healthcheck = new()
            {
                Test = [.. test],
                Interval = TimeSpan.FromSeconds(intervalSeconds ?? 30).ToDockerDuration(),
                Timeout = TimeSpan.FromSeconds(timeoutSeconds ?? 30).ToDockerDuration(),
                StartPeriod = TimeSpan.FromSeconds(startPeriodSeconds ?? 0).ToDockerDuration(),
                // Note: Aspire.Hosting.Docker does not support StartInterval
                // StartInterval = TimeSpan.FromSeconds(startIntervalSeconds ?? 5).ToDockerDuration()
            };

            if (retries.HasValue)
            {
                serviceNode.Healthcheck.Retries = retries.Value;
            }
        }
    }

    extension(ProbeAnnotation probe)
    {
        public DockerHealthcheckOptions ToDockerHealthcheckOptions()
        {
            return new()
            {
                IntervalSeconds = probe.PeriodSeconds,
                TimeoutSeconds = probe.TimeoutSeconds,
                StartPeriodSeconds = probe.InitialDelaySeconds,
                Retries = probe.FailureThreshold,
                // StartIntervalSeconds = probe.InitialPeriodSeconds // This relatively new Docker engine feature is not supported Aspire Probes.
            };
        }
    }

    extension(TimeSpan ts)
    {
        public string ToDockerDuration()
        {
            if (ts.TotalSeconds < 1)
            {
                return "0s";
            }

            StringBuilder sb = new();

            if (ts.Days > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{ts.Days}d");
            }

            if (ts.Hours > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{ts.Hours}h");
            }

            if (ts.Minutes > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{ts.Minutes}m");
            }

            if (ts.Seconds > 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{ts.Seconds}s");
            }

            return sb.Length == 0 ? "0s" : sb.ToString();
        }
    }
}
