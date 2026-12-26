using ClaimsAssist.Application.Claims;
using ClaimsAssist.Application.Extraction;
using ClaimsAssist.Application.Policies;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Application.Processing;
using ClaimsAssist.Application.System;
using ClaimsAssist.Domain.Triage;
using ClaimsAssist.Infrastructure.Ai;
using ClaimsAssist.Infrastructure.Documents;
using ClaimsAssist.Infrastructure.Health;
using ClaimsAssist.Infrastructure.Persistence;
using ClaimsAssist.Infrastructure.Processing;
using ClaimsAssist.Infrastructure.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace ClaimsAssist.Infrastructure;

/// <summary>Registers the infrastructure adapters: databases, text extraction, the AI provider and the worker.</summary>
public static partial class DependencyInjection
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddOptions<ConnectionSettings>().Bind(configuration.GetSection("ConnectionStrings")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<DatabaseSettings>().Bind(configuration.GetSection("Database")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<ProcessingOptions>().Bind(configuration.GetSection("Processing")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<TriageOptions>().Bind(configuration.GetSection("Triage")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AiOptions>().Bind(configuration.GetSection("Ai")).ValidateOnStart();
        services.AddSingleton<IValidateOptions<AiOptions>, AiOptionsValidator>();
        services.AddSingleton(TimeProvider.System);

        AddPersistence(services);
        AddAi(services);
        AddUseCases(services);

        var processing = configuration.GetSection("Processing").Get<ProcessingOptions>() ?? new ProcessingOptions();
        services.AddSingleton<WorkSignal>();
        services.AddSingleton<IWorkSignal>(sp => sp.GetRequiredService<WorkSignal>());
        if (processing.Enabled)
        {
            services.AddHostedService<ClaimProcessingWorker>();
        }
        services.AddSingleton(new AppInfo(configuration["App:Version"] ?? "dev", environment.EnvironmentName, processing.Enabled));

        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(2))
            .AddCheck<MongoHealthCheck>("mongo", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(2));
        return services;
    }

    private static void AddPersistence(IServiceCollection services)
    {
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
        services.AddSingleton<IAiRunLog, MongoAiRunLog>();
        services.AddSingleton<ITextExtractor, PdfPigTextExtractor>();
    }

    private static void AddAi(IServiceCollection services)
    {
        services.AddSingleton<ILlmJsonClient>(sp =>
        {
            var ai = sp.GetRequiredService<IOptions<AiOptions>>().Value;
            return ai.Provider switch
            {
                AiProviders.Ollama => new OllamaLlmJsonClient(
                    new HttpClient { BaseAddress = new Uri(ai.Ollama.BaseUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(ai.TimeoutSeconds) },
                    ai.Ollama, ai.MaxOutputTokens),
                AiProviders.OpenAi => new OpenAiCompatibleLlmJsonClient(ai.OpenAi, ai.MaxOutputTokens, ai.TimeoutSeconds),
                AiProviders.Fake => new FakeLlmJsonClient(ai.Fake),
                _ => throw new InvalidOperationException($"unknown Ai:Provider '{ai.Provider}'"),
            };
        });
        services.AddSingleton<PromptCatalog>();
        services.AddSingleton(sp => new ExtractorSettings(sp.GetRequiredService<IOptions<AiOptions>>().Value.MaxDocumentChars));
        services.AddSingleton<ClaimExtractor>();
        services.AddSingleton(sp =>
        {
            var t = sp.GetRequiredService<IOptions<TriageOptions>>().Value;
            return new TriageSettings(t.MinConfidence, t.FastTrackMaxAmount, t.LateReportingDays);
        });
        services.AddSingleton(sp =>
        {
            var p = sp.GetRequiredService<IOptions<ProcessingOptions>>().Value;
            return new ProcessingSettings(TimeSpan.FromSeconds(p.LeaseSeconds), p.MaxAttempts);
        });
    }

    private static void AddUseCases(IServiceCollection services)
    {
        services.AddScoped<SubmitClaim>();
        services.AddScoped<ListClaims>();
        services.AddScoped<GetClaim>();
        services.AddScoped<GetDocument>();
        services.AddScoped<FindPolicies>();
        services.AddScoped<GetPolicy>();
        services.AddScoped<ProcessNextClaim>();
        services.AddScoped<ReviewClaim>();
        services.AddScoped<ReprocessClaim>();
        services.AddSingleton<GetSystemInfo>();
    }

    /// <summary>Rule 6: one start-up line that says which AI is answering.</summary>
    public static void LogAiMode(this IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var llm = services.GetRequiredService<ILlmJsonClient>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("ClaimsAssist.Ai");
        LogAi(logger, llm.Provider, llm.Model, PromptCatalog.ExtractPromptVersion, llm.IsLocal);
        if (llm.Provider == AiProviders.Fake)
        {
            LogFake(logger);
        }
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
        var retention = scope.ServiceProvider.GetRequiredService<IOptions<AiOptions>>().Value.RunRetentionDays;
        await MongoSetup.EnsureIndexesAsync(scope.ServiceProvider.GetRequiredService<IMongoDatabase>(), retention, ct);
        if (settings.SeedDemoData)
        {
            var added = await DemoSeeder.SeedAsync(db, ct);
            LogSeeded(logger, added);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database ready; {Added} demo policies added")]
    private static partial void LogSeeded(ILogger logger, int added);

    [LoggerMessage(Level = LogLevel.Information, Message = "AI provider={Provider} model={Model} prompt={Prompt} local={Local}")]
    private static partial void LogAi(ILogger logger, string provider, string model, string prompt, bool local);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI provider is FAKE: suggestions come from regex rules, not a model")]
    private static partial void LogFake(ILogger logger);
}
