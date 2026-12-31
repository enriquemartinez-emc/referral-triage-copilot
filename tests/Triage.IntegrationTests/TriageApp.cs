using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Triage.IntegrationTests.PostgresServer))]

namespace Triage.IntegrationTests;

/// <summary>One Postgres container for the whole test run.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(
        "pgvector/pgvector:pg17"
    ).Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    /// <summary>A database that already exists.</summary>
    public string ExistingDatabase => _container.GetConnectionString();

    /// <summary>A connection string for a database that the app creates on first use.</summary>
    public string NewDatabase() =>
        new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
        }.ConnectionString;
}

/// <summary>The API running in memory against its own database. Create two on one database to test a restart.</summary>
public sealed class TriageApp(string connectionString, IChatClient? model = null)
    : WebApplicationFactory<Triage.Api.Triage.TriageService>
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:triage", connectionString);
        // Tests must never call a real model, whatever is configured on this machine.
        builder.UseSetting("Ai:Provider", "Replay");
        if (model is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(model));
        }
    }
}
