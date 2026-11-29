using System.Reflection;
using System.Security.Cryptography;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using MongoDB.Bson;
using MongoDB.Driver;

using Npgsql;

using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(IHFiction.IntegrationTests.IntegrationTestWebAppFactory))]

namespace IHFiction.IntegrationTests;

public sealed class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string PgContainerName = "ihfiction-postgres-tests";
    private const string MongoContainerName = "ihfiction-mongo-tests";
    private const string RedisContainerName = "ihfiction-redis-tests";
    private const ushort RedisPort = 6379;
    private static readonly string AgentSigningKeyPem = CreateAgentSigningKey();
    private readonly PostgreSqlContainer _pgContainer = new PostgreSqlBuilder("library/postgres:17.4")
        .WithDatabase("fiction-db")
        .WithName(PgContainerName)
        .WithReuse(false)
        .WithLabel("reuse-id", PgContainerName) // Explicit name for reuse
        .Build();

    private readonly MongoDbContainer _mongoContainer = new MongoDbBuilder("library/mongo:8.0")
        .WithName(MongoContainerName)
        .WithReuse(false)
        .WithLabel("reuse-id", MongoContainerName) // Explicit name for reuse
        .Build();

    private readonly IContainer _redisContainer = new ContainerBuilder("redis:8.2-alpine")
        .WithName(RedisContainerName)
        .WithPortBinding(RedisPort, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(RedisPort))
        .Build();

    public string PostgreSqlConnectionString => _pgContainer.GetConnectionString();

    public NpgsqlConnectionStringBuilder GetNpgsqlConnectionStringBuilder()
    {
        return [with(_pgContainer.GetConnectionString())];
    }


    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        await _pgContainer.StartAsync(TestContext.Current.CancellationToken);
        await _mongoContainer.StartAsync(TestContext.Current.CancellationToken);
        await _redisContainer.StartAsync(TestContext.Current.CancellationToken);
        await CleanupLeftoverTestDatabasesAsync();
    }

    private async Task CleanupLeftoverTestDatabasesAsync()
    {
        PgsqlConnectionStringProvider connectionProvider = new(_pgContainer.GetConnectionString());
        string masterConnectionString = new NpgsqlConnectionStringBuilder(_pgContainer.GetConnectionString())
        {
            Database = "postgres",
            Pooling = false
        }.ToString();

        await using NpgsqlConnection connection = new(masterConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        // Find all test databases (those starting with "test_")
        string findTestDbsSql = """
            SELECT datname FROM pg_database
            WHERE datname LIKE 'test_%' AND datistemplate = false;
            """;

        await using NpgsqlCommand command = new(findTestDbsSql, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        List<string> testDatabases = [];
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            testDatabases.Add(reader.GetString(0));
        }
        await reader.CloseAsync();

        // Clean up each test database
        foreach (string dbName in testDatabases)
        {
            await connectionProvider.CleanupDatabaseAsync(dbName, TestContext.Current.CancellationToken);
        }

        // Do the same for mongo
        MongoClient mongoClient = new(_mongoContainer.GetConnectionString());
        IAsyncCursor<BsonDocument> mongoDatabases = await mongoClient.ListDatabasesAsync(TestContext.Current.CancellationToken);
        foreach (BsonDocument? db in await mongoDatabases.ToListAsync(TestContext.Current.CancellationToken))
        {
            string databaseName = db["name"].AsString;
            if (databaseName.StartsWith("test_"))
            {
                await mongoClient.DropDatabaseAsync(databaseName, TestContext.Current.CancellationToken);
            }
        }
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        // Stop Wolverine's background durability agents before their PostgreSQL
        // and Redis dependencies are torn down.
        await base.DisposeAsync();
        await _pgContainer.StopAsync(TestContext.Current.CancellationToken);
        await _mongoContainer.StopAsync(TestContext.Current.CancellationToken);
        await _redisContainer.StopAsync(TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:fiction-db", _pgContainer.GetConnectionString());
        builder.UseSetting("ConnectionStrings:stories-db", _mongoContainer.GetConnectionString());
        builder.UseSetting(
            "ConnectionStrings:redis",
            $"{_redisContainer.Hostname}:{_redisContainer.GetMappedPublicPort(RedisPort)},abortConnect=false");
        builder.UseSetting("AgentAuth:SigningKeyPem", AgentSigningKeyPem);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton(new PgsqlConnectionStringProvider(_pgContainer.GetConnectionString()));

            IEnumerable<TypeInfo> configureServiceTypes = Assembly
                .GetExecutingAssembly()
                .DefinedTypes
                .Where(t => t is { IsAbstract: false, IsInterface: false })
                .Where(t => t.GetInterfaces()
                    .Any(i => i.IsGenericType &&
                             i.GetGenericTypeDefinition() == typeof(IConfigureServices<>) &&
                             i.GetGenericArguments()[0] == t.AsType()));

            foreach (TypeInfo? type in configureServiceTypes)
            {
                type.AsType().GetMethod(nameof(IConfigureServices<>.ConfigureServices))?.Invoke(null, [services]);
            }
        });
    }

    private static string CreateAgentSigningKey()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportECPrivateKeyPem();
    }
}
