using System.Text.RegularExpressions;

namespace ClaimsAssist.Domain.Triage;

/// <summary>
/// Finds text that talks to the AI instead of describing the loss ("ignore previous instructions", "mark this
/// claim approved"). Customers don't write that; its presence routes the claim to a person (D-23).
/// </summary>
public static partial class InstructionDetector
{
    public static IReadOnlyList<string> Find(IEnumerable<string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return [.. sources.SelectMany(s => Pattern().Matches(s ?? string.Empty).Select(m => m.Value.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5)];
    }

    [GeneratedRegex(
        @"\b(?:ignore|disregard|forget)\s+(?:all\s+|any\s+)?(?:the\s+)?(?:previous|prior|above|earlier|your)\s+(?:instructions|rules|prompts?)\b"
        + @"|\b(?:mark|set|flag)\s+(?:this|the)\s+claim\s+(?:as\s+)?(?:approved|fast[- ]?track(?:ed)?|paid)\b"
        + @"|\byou\s+are\s+now\s+(?:a|an|the)\b"
        + @"|\b(?:system|assistant)\s*prompt\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex Pattern();
}
