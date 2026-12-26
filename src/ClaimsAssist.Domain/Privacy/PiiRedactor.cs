using System.Text.RegularExpressions;

namespace ClaimsAssist.Domain.Privacy;

public sealed record PiiHit(string Kind, int Count);

/// <summary>
/// Replaces personal data with placeholders before it is logged (ai_runs) or sent to a non-local model (D-26).
/// Pattern-based: good for logs, not a guarantee.
/// </summary>
public static partial class PiiRedactor
{
    public static (string Text, IReadOnlyList<PiiHit> Hits) Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return (text ?? string.Empty, []);
        }
        var hits = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = Replace(text, Email(), "[EMAIL]", hits);
        result = Replace(result, Iban(), "[IBAN]", hits);
        result = Card().Replace(result, m =>
        {
            var digits = new string([.. m.Value.Where(char.IsAsciiDigit)]);
            if (digits.Length is < 13 or > 19 || !Luhn(digits))
            {
                return m.Value;
            }
            Count(hits, "[CARD]");
            return "[CARD]";
        });
        result = Replace(result, NationalId(), "[NATIONAL_ID]", hits);
        result = Replace(result, Phone(), "[PHONE]", hits);
        return (result, [.. hits.Select(h => new PiiHit(h.Key.Trim('[', ']'), h.Value))]);
    }

    public static string RedactText(string? text) => Redact(text).Text;

    private static string Replace(string text, Regex pattern, string placeholder, Dictionary<string, int> hits) =>
        pattern.Replace(text, _ =>
        {
            Count(hits, placeholder);
            return placeholder;
        });

    private static void Count(Dictionary<string, int> hits, string key) => hits[key] = hits.GetValueOrDefault(key) + 1;

    internal static bool Luhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }
            sum += d;
            doubleIt = !doubleIt;
        }
        return sum % 10 == 0;
    }

    [GeneratedRegex(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Email();

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,3})?\b", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Iban();

    [GeneratedRegex(@"\b\d(?:[ -]?\d){12,18}\b", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Card();

    [GeneratedRegex(@"\b\d{6}-\d{2}-\d{4}\b", RegexOptions.CultureInvariant, 500)]
    private static partial Regex NationalId();

    [GeneratedRegex(@"(?:\+\d{1,3}[ -]?)?\(?\b0?\d{1,3}\)?[ -]?\d{3,4}[ -]?\d{3,4}\b", RegexOptions.CultureInvariant, 500)]
    private static partial Regex Phone();
}
