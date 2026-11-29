namespace IHFiction.AppHost.Extensions;

/// <summary>Marks a Swarm service as an endpoint monitored by the production watchdog.</summary>
internal sealed record WatchdogTargetAnnotation(string ResourceName, string ServiceName, string Host, int Port, bool RestartOnFailure);

/// <summary>Opt-in watchdog integration for Aspire compute resources.</summary>
internal static class WatchdogExtensions
{
    extension<TResource>(IResourceBuilder<TResource> builder) where TResource : IComputeResource
    {
        /// <summary>Monitor this service from the production Swarm overlay.</summary>
        public IResourceBuilder<TResource> WithWatchdog(
            string? host = null,
            int port = 8080,
            bool restartOnFailure = false)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(port);

            return builder.WithWatchdogRegistration(host ?? builder.Resource.Name, port, restartOnFailure);
        }
    }

}
