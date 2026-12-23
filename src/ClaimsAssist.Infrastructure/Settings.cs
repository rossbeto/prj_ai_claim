using System.ComponentModel.DataAnnotations;

namespace ClaimsAssist.Infrastructure;

public sealed class ConnectionSettings
{
    [Required] public string Postgres { get; set; } = "";
    [Required] public string Mongo { get; set; } = "";
}

public sealed class DatabaseSettings
{
    /// <summary>Apply EF migrations, create Mongo indexes and seed demo data at start-up.</summary>
    public bool MigrateOnStartup { get; set; }

    public bool SeedDemoData { get; set; } = true;

    [Required] public string MongoDatabase { get; set; } = "claims_assist";
}
