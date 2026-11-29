using IHFiction.Data;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using MongoDB.Driver;

using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace IHFiction.IntegrationTests;

internal static class IntegrationTestServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddKeyedTestFictionDbContext<TTest>(
        Action<NpgsqlDbContextOptionsBuilder>? configureNpgsql = null,
        bool configurePendingModelWarning = true,
        bool useDefaultInterceptors = true)
        {
            services.AddKeyedScoped(
                typeof(TTest).Name,
                (sp, key) =>
                {
                    string connectionString = sp.GetRequiredService<PgsqlConnectionStringProvider>()
                        .GetConnectionStringForDatabase($"test_{typeof(TTest).Name}");

                    DbContextOptionsBuilder<FictionDbContext> builder = new DbContextOptionsBuilder<FictionDbContext>()
                        .UseNpgsql(connectionString, options => configureNpgsql?.Invoke(options))
                        .UseSnakeCaseNamingConvention();

                    if (configurePendingModelWarning)
                    {
                        builder.ConfigureWarnings(w => w.Log(RelationalEventId.PendingModelChangesWarning));
                    }

                    if (useDefaultInterceptors)
                    {
                        builder.WithDefaultInterceptors(sp.GetRequiredService<TimeProvider>());
                    }

                    return new FictionDbContext(builder.Options);
                });

            return services;
        }

        public IServiceCollection AddKeyedTestWorkBodyCollection<TTest>()
        {
            services.AddKeyedScoped(
                typeof(TTest).Name,
                static (sp, key) => sp.GetRequiredService<IMongoClient>()
                    .GetDatabase($"test_stories_{typeof(TTest).Name}")
                    .GetCollection<WorkBody>("works"));

            return services;
        }
    }

}