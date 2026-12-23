using DotNet.Testcontainers.Builders;
using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ClaimsAssist.IntegrationTests.Infra.InfraFixture))]

namespace ClaimsAssist.IntegrationTests.Infra;

/// <summary>One Postgres 18 and one Mongo 8 container per test run (D-41). Tests skip when Docker is unavailable.</summary>
public sealed class InfraFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private MongoDbContainer? _mongo;

    public string? SkipReason { get; private set; }

    public string PostgresConnectionString => _postgres?.GetConnectionString() ?? throw new InvalidOperationException(SkipReason);

    public string MongoConnectionString => _mongo?.GetConnectionString() ?? throw new InvalidOperationException(SkipReason);

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:18").Build();
            _mongo = new MongoDbBuilder("mongo:8").Build();
            await Task.WhenAll(_postgres.StartAsync(), _mongo.StartAsync());
        }
        catch (DockerUnavailableException ex)
        {
            SkipReason = "Docker is not available: " + ex.Message;
        }
    }

    public void SkipIfUnavailable()
    {
        if (SkipReason is not null)
        {
            Assert.Skip(SkipReason);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
        if (_mongo is not null)
        {
            await _mongo.DisposeAsync();
        }
    }
}
