using System.Text;
using ClaimsAssist.Domain.Claims;

namespace ClaimsAssist.Application.Extraction;

/// <summary>Grounding check (D-23): every quote must appear in the narrative or a document, give or take whitespace, case and typography.</summary>
public static class EvidenceChecker
{
    /// <summary>The fields whose quote is not found in any source (distinct, in order).</summary>
    public static IReadOnlyList<string> Missing(IReadOnlyList<Evidence> evidence, IReadOnlyList<string> sources)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(sources);
        var normalised = sources.Select(Normalise).ToList();
        return [.. evidence.Where(e => !normalised.Any(s => s.Contains(Normalise(e.Quote), StringComparison.Ordinal)))
            .Select(e => e.Field).Distinct(StringComparer.Ordinal)];
    }

    public static string Normalise(string text)
    {
        var sb = new StringBuilder(text.Length);
        var space = false;
        foreach (var raw in text.Trim())
        {
            var c = raw switch
            {
                '\u2018' or '\u2019' or '\u201A' or '\u2032' => '\'',
                '\u201C' or '\u201D' or '\u201E' or '\u2033' => '"',
                '\u2010' or '\u2011' or '\u2012' or '\u2013' or '\u2014' or '\u2212' => '-',
                '\u00A0' => ' ',
                _ => raw,
            };
            if (char.IsWhiteSpace(c))
            {
                space = true;
                continue;
            }
            if (space && sb.Length > 0)
            {
                sb.Append(' ');
            }
            space = false;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
