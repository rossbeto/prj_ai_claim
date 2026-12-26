using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ClaimsAssist.Infrastructure.Ai;

/// <summary>Config section <c>Ai</c>.</summary>
public static class AiProviders
{
    public const string Ollama = "ollama";
    public const string OpenAi = "openai";
    public const string Fake = "fake";
}

public sealed class AiOptions
{
    public string Provider { get; set; } = AiProviders.Ollama;

    /// <summary>Total characters of document text per prompt (CPU models have small contexts).</summary>
    public int MaxDocumentChars { get; set; } = 12_000;

    public int MaxOutputTokens { get; set; } = 1_500;

    public int TimeoutSeconds { get; set; } = 300;

    /// <summary>Days an <c>ai_runs</c> record is kept (Mongo TTL index).</summary>
    public int RunRetentionDays { get; set; } = 14;

    /// <summary>Must be set explicitly to run the fake provider in Production (never silently).</summary>
    public bool AllowFakeInProduction { get; set; }

    public OllamaOptions Ollama { get; set; } = new();

    public OpenAiOptions OpenAi { get; set; } = new();

    public FakeOptions Fake { get; set; } = new();
}

public sealed class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";

    public string Model { get; set; } = "qwen3:4b";

    public string KeepAlive { get; set; } = "30m";

    /// <summary>qwen3 "thinking" off: otherwise the output tokens explode and the JSON gets cut.</summary>
    public bool Think { get; set; }
}

public sealed class OpenAiOptions
{
    /// <summary>Any OpenAI-compatible endpoint, e.g. http://127.0.0.1:11434/v1 (Ollama) or an Azure OpenAI deployment.</summary>
    public string Endpoint { get; set; } = "http://127.0.0.1:11434/v1";

    public string Model { get; set; } = "qwen3:4b";

    /// <summary>From the environment (<c>Ai__OpenAi__ApiKey</c>), never from a file in the repo.</summary>
    public string? ApiKey { get; set; }
}

public sealed class FakeOptions
{
    public int DelayMs { get; set; } = 800;
}

internal sealed class AiOptionsValidator(IHostEnvironment environment) : IValidateOptions<AiOptions>
{
    public ValidateOptionsResult Validate(string? name, AiOptions options)
    {
        var errors = new List<string>();
        switch (options.Provider)
        {
            case AiProviders.Ollama:
                if (!LocalUrlGuard.IsLocal(options.Ollama.BaseUrl))
                {
                    errors.Add($"Ai:Ollama:BaseUrl '{options.Ollama.BaseUrl}' is not a local URL (loopback, private IP, host.docker.internal)");
                }
                if (string.IsNullOrWhiteSpace(options.Ollama.Model))
                {
                    errors.Add("Ai:Ollama:Model is required");
                }
                break;
            case AiProviders.OpenAi:
                if (!Uri.TryCreate(options.OpenAi.Endpoint, UriKind.Absolute, out _))
                {
                    errors.Add($"Ai:OpenAi:Endpoint '{options.OpenAi.Endpoint}' is not an absolute URL");
                }
                if (!LocalUrlGuard.IsLocal(options.OpenAi.Endpoint) && string.IsNullOrWhiteSpace(options.OpenAi.ApiKey))
                {
                    errors.Add("Ai:OpenAi:ApiKey is required for a non-local endpoint");
                }
                break;
            case AiProviders.Fake:
                if (environment.IsProduction() && !options.AllowFakeInProduction)
                {
                    errors.Add("Ai:Provider 'fake' is refused in Production (set Ai:AllowFakeInProduction=true for a demo deployment)");
                }
                break;
            default:
                errors.Add($"Ai:Provider '{options.Provider}' is not one of ollama, openai, fake");
                break;
        }
        if (options.MaxDocumentChars is < 1_000 or > 200_000)
        {
            errors.Add("Ai:MaxDocumentChars must be 1000..200000");
        }
        if (options.RunRetentionDays is < 1 or > 365)
        {
            errors.Add("Ai:RunRetentionDays must be 1..365");
        }
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
