using IHFiction.FictionApi.Infrastructure;

namespace IHFiction.FictionApi.Extensions;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Minor Code Smell",
    "S3251:Implementations should be provided for \"partial\" methods",
    Justification = "Implementation is source-generated")]
internal static partial class EndpointExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers all endpoint implementations with the dependency injection container.
        /// This method uses source-generated registration for AOT compatibility.
        /// </summary>
        /// <returns>The service collection for method chaining.</returns>
        public IServiceCollection AddEndpoints()
        {
            AddGeneratedEndpoints(services);

            return services;
        }

        /// <summary>
        /// Registers all use case classes that implement IUseCase with the dependency injection container.
        /// This method uses source-generated registration for AOT compatibility.
        /// </summary>
        /// <returns>The service collection for method chaining.</returns>
        public IServiceCollection AddUseCases()
        {
            AddGeneratedUseCases(services);

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Maps all registered endpoints to the application's request pipeline.
        /// </summary>
        /// <returns>The application builder for method chaining.</returns>
        public IApplicationBuilder MapEndpoints()
        {
            foreach (IEndpoint endpoint in app.Services.GetRequiredService<IEnumerable<IEndpoint>>())
            {
                endpoint
                    .MapEndpoint(app)
                    .WithName(endpoint.Name)
                    .AddEndpointFilter<DataShapingEndpointFilter>()
                    .ApplyDefaultRateLimitPolicy();
            }

            return app;
        }
    }

    private static partial void AddGeneratedEndpoints(IServiceCollection services);

    private static partial void AddGeneratedUseCases(IServiceCollection services);
}