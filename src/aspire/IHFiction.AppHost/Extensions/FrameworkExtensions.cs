namespace IHFiction.AppHost.Extensions;

internal static class FrameworkExtensions
{
    extension(ContainerRegistryReferenceAnnotation reference)
    {
        public async Task<string?> ToRegistryStringAsync(CancellationToken cancellationToken = default)
        {
            string? registry = await reference.Registry.Endpoint.GetValueAsync(cancellationToken).ConfigureAwait(false);
            string? repository = reference.Registry.Repository is { } repo ? await repo.GetValueAsync(cancellationToken).ConfigureAwait(false) : null;

            return repository is null ? registry : $"{registry}/{repository}";
        }
    }

}