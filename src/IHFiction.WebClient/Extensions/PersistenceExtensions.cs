using IHFiction.Data;
using IHFiction.Data.Contexts;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace IHFiction.WebClient.Extensions;

internal static class PersistenceExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        public IHostApplicationBuilder AddPersistenceServices()
        {
            builder.AddNpgsqlDbContext<FictionDbContext>(
                "fiction-db",
                configureDbContextOptions: static (options) => options
                    .UseNpgsql(static options => options.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Application))
                    .UseSnakeCaseNamingConvention());

            IDataProtectionBuilder dataProtection = builder.Services.AddDataProtection()
                .SetApplicationName("IHFiction.WebClient");

            if (builder.Environment.IsProduction())
            {
                dataProtection.PersistKeysToDbContext<FictionDbContext>();
            }
            else
            {
                string userDataDirectory = OperatingSystem.IsWindows()
                    ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                    : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrWhiteSpace(userDataDirectory))
                {

                    throw new InvalidOperationException("A user data directory is required to persist Data Protection keys.");
                }


                DirectoryInfo keyDirectory = OperatingSystem.IsWindows()
                    ? new DirectoryInfo(Path.Combine(userDataDirectory, "ASP.NET", "DataProtection-Keys"))
                    : new DirectoryInfo(Path.Combine(userDataDirectory, ".aspnet", "DataProtection-Keys"));
                dataProtection.PersistKeysToFileSystem(keyDirectory);

                if (OperatingSystem.IsWindows())
                {

                    dataProtection.ProtectKeysWithDpapi();
                }

            }

            return builder;
        }
    }

}
