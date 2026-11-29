using System.Security.Cryptography;

using FluentAssertions;

using IHFiction.ServiceDefaults;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace IHFiction.UnitTests.AppHost;

public sealed class SwarmSecretConfigurationTests
{
    [Fact]
    public void ServiceDefaults_LoadsNamedConnectionsAndMultilineSigningKey_FromMountedSecretFiles()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("ihfiction-swarm-secrets-");
        try
        {
            using ECDsa signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string pem = signingKey.ExportECPrivateKeyPem();
            Dictionary<string, string> secrets = new()

            {
                ["ConnectionStrings__fiction-db"] = "Host=database;Database=fiction-db;Username=test;Password=fixture",
                ["ConnectionStrings__stories-db"] = "mongodb://test:fixture@documents/stories-db",
                ["ConnectionStrings__redis"] = "cache,password=fixture",
                ["AgentAuth__SigningKeyPem"] = pem
            };
            foreach ((string? name, string? value) in secrets)
            {
                File.WriteAllText(Path.Combine(directory.FullName, name), value);
            }


            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.Configuration["SecretsPath"] = directory.FullName;
            builder.AddServiceDefaults();

            builder.Configuration.GetConnectionString("fiction-db").Should().Be(secrets["ConnectionStrings__fiction-db"]);
            builder.Configuration.GetConnectionString("stories-db").Should().Be(secrets["ConnectionStrings__stories-db"]);
            builder.Configuration.GetConnectionString("redis").Should().Be(secrets["ConnectionStrings__redis"]);
            using ECDsa loaded = ECDsa.Create();
            loaded.ImportFromPem(builder.Configuration["AgentAuth:SigningKeyPem"]);
            loaded.ExportSubjectPublicKeyInfo().Should().Equal(signingKey.ExportSubjectPublicKeyInfo());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
