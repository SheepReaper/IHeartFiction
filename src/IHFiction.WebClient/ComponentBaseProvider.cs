using System.Reflection;

using Sidio.Sitemap.Blazor;

namespace IHFiction.WebClient;

internal sealed class ComponentBaseProvider : IComponentBaseProvider
{
    public IReadOnlyCollection<Type> GetComponentBaseTypes()
    {
        List<Assembly?> assemblies = [Assembly.GetEntryAssembly(), typeof(SharedWeb._Imports).Assembly];

        return [.. assemblies.Where(static a => a is not null)
        .SelectMany(static a => a!.GetTypes()
            .Where(static t => typeof(Microsoft.AspNetCore.Components.ComponentBase).IsAssignableFrom(t)))
            ];
    }
}