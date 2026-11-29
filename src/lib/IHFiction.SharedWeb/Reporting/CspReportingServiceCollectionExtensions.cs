using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.SharedWeb.Reporting;

public static class CspReportingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddCspReportStorage()
        {
            services.AddScoped<CspReportStorageService>();
            return services;
        }
    }

}
