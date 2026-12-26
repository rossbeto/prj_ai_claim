using System.Collections.Concurrent;
using System.Reflection;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Extraction;

/// <summary>Versioned prompts embedded in this assembly (D-24). A change is a new file and a new version.</summary>
public sealed class PromptCatalog
{
    public const string ExtractName = "claims-extract";
    public const string ExtractVersion = "v1";

    public static string ExtractPromptVersion => $"{ExtractName}.{ExtractVersion}";

    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.Ordinal);

    public string Get(string name, string version) => _cache.GetOrAdd($"{name}.{version}", static key => Load(key));

    private static string Load(string key)
    {
        var resource = $"ClaimsAssist.Application.Extraction.Prompts.{key}.md";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"prompt {key} is not embedded ({resource})");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("{LOSS_TYPES}", string.Join(", ", Enum.GetNames<LossType>()), StringComparison.Ordinal).Trim();
    }
}
