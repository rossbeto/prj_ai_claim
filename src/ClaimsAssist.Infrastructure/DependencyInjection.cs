using ClaimsAssist.Application.Claims;
using ClaimsAssist.Application.Policies;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Infrastructure.Documents;
using ClaimsAssist.Infrastructure.Health;
using ClaimsAssist.Infrastructure.Persistence;
using ClaimsAssist.Infrastructure.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ClaimsAssist.Infrastructure;

/// <summary>Registers the infrastructure adapters (databases, text extraction; AI providers and worker).</summary>
public static partial class DependencyInjection
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ConnectionSettings>().Bind(configuration.GetSection("ConnectionStrings")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<DatabaseSettings>().Bind(configuration.GetSection("Database")).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(TimeProvider.System);

        services.AddDbContext<ClaimsDbContext>((sp, o) => o
            .UseNpgsql(sp.GetRequiredService<IOptions<ConnectionSettings>>().Value.Postgres)
            .UseSnakeCaseNamingConvention());

        MongoSetup.RegisterConventions();
        services.AddSingleton<IMongoClient>(sp =>
        {
            var settings = MongoClientSettings.FromConnectionString(sp.GetRequiredService<IOptions<ConnectionSettings>>().Value.Mongo);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
            return new MongoClient(settings);
        });
        services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>()
            .GetDatabase(sp.GetRequiredService<IOptions<DatabaseSettings>>().Value.MongoDatabase));

        services.AddScoped<IPolicyRepository, EfPolicyRepository>();
        services.AddScoped<IClaimRepository, EfClaimRepository>();
        services.AddSingleton<IDocumentStore, MongoDocumentStore>();
        services.AddSingleton<ITextExtractor, PdfPigTextExtractor>();
        services.AddSingleton<IWorkSignal, NoopWorkSignal>();

        services.AddScoped<SubmitClaim>();
        services.AddScoped<ListClaims>();
        services.AddScoped<GetClaim>();
        services.AddScoped<GetDocument>();
        services.AddScoped<FindPolicies>();
        services.AddScoped<GetPolicy>();

        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(2))
            .AddCheck<MongoHealthCheck>("mongo", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(2));
        return services;
    }

    /// <summary>Migrations, Mongo indexes and demo data, when <c>Database:MigrateOnStartup</c> is on.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.GetRequiredService<IOptions<DatabaseSettings>>().Value;
        if (!settings.MigrateOnStartup)
        {
            return;
        }
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ClaimsAssist.Database");
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        await db.Database.MigrateAsync(ct);
        await MongoSetup.EnsureIndexesAsync(scope.ServiceProvider.GetRequiredService<IMongoDatabase>(), ct);
        if (settings.SeedDemoData)
        {
            var added = await DemoSeeder.SeedAsync(db, ct);
            LogSeeded(logger, added);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database ready; {Added} demo policies added")]
    private static partial void LogSeeded(ILogger logger, int added);
}

/// <summary>Until the worker exists, a submit has nobody to wake.</summary>
internal sealed class NoopWorkSignal : IWorkSignal
{
    public void Notify()
    {
    }
}
