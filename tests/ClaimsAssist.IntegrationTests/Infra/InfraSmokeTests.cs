namespace ClaimsAssist.IntegrationTests.Infra;

/// <summary>Proves the Testcontainers setup works; later phases replace it with real repository tests.</summary>
public class InfraSmokeTests(InfraFixture infra)
{
    [Fact]
    public void Postgres_and_Mongo_containers_start()
    {
        infra.SkipIfUnavailable();

        Assert.Contains("Host=", infra.PostgresConnectionString, StringComparison.Ordinal);
        Assert.StartsWith("mongodb://", infra.MongoConnectionString, StringComparison.Ordinal);
    }
}
