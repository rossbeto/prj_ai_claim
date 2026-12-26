using System.Globalization;
using System.Text;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;
using ClaimsAssist.Domain.Privacy;

namespace ClaimsAssist.Application.Extraction;

public sealed record ExtractorSettings(int MaxDocumentChars = 12_000);

public sealed record SourceDocument(string Name, string Text);

public sealed record ExtractionInput(Product Product, PolicyPeriod Period, string Narrative, IReadOnlyList<SourceDocument> Documents);

/// <summary>One model call: what was sent, what came back, what was wrong with it.</summary>
public sealed record AttemptLog(
    int Call, DateTimeOffset StartedAt, string System, string User, LlmRawResult? Raw, bool ParsedOk,
    IReadOnlyList<string> Errors, IReadOnlyList<string> EvidenceMisses);

public sealed record ExtractionOutcome(ClaimSuggestion? Suggestion, IReadOnlyList<string> EvidenceMisses, IReadOnlyList<AttemptLog> Attempts)
{
    public bool Succeeded => Suggestion is not null;
}

/// <summary>
/// Prompt → model (schema-constrained) → strip fence → parse → validate → one retry with the errors → evidence check (D-22, D-23).
/// </summary>
public sealed class ClaimExtractor(ILlmJsonClient llm, PromptCatalog prompts, ExtractorSettings settings, TimeProvider time)
{
    public const int MaxCalls = 2;
    public const string Purpose = "extract";
    public const string TruncatedText = "[… truncated]";

    public string Provider => llm.Provider;

    public string Model => llm.Model;

    public async Task<ExtractionOutcome> ExtractAsync(ExtractionInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var system = prompts.Get(PromptCatalog.ExtractName, PromptCatalog.ExtractVersion);
        var user = BuildUserMessage(input, settings.MaxDocumentChars);
        var sources = new List<string> { input.Narrative };
        sources.AddRange(input.Documents.Select(d => d.Text));
        if (!llm.IsLocal)
        {
            user = PiiRedactor.RedactText(user);
            sources = [.. sources.Select(PiiRedactor.RedactText)];
        }

        var request = new LlmRequest(system, [new LlmMessage(LlmRole.User, user)], ExtractionSchema.Json(), Purpose);
        var attempts = new List<AttemptLog>();
        for (var call = 1; call <= MaxCalls; call++)
        {
            var startedAt = time.GetUtcNow();
            LlmRawResult raw;
            try
            {
                raw = await llm.CompleteJsonAsync(request, ct);
            }
            catch (LlmUnavailableException ex)
            {
                attempts.Add(new AttemptLog(call, startedAt, system, Transcript(request), null, false, [ex.Message], []));
                throw new ExtractionUnavailableException(ex.Message, attempts, ex);
            }
            var (dto, errors) = ExtractionParser.Parse(JsonText.StripFence(raw.Text));
            if (raw.Truncated)
            {
                errors = [.. errors, "the answer was cut off at the output token limit (raise Ai:MaxOutputTokens)"];
            }
            if (dto is not null && errors.Count == 0)
            {
                var suggestion = ExtractionMapper.ToSuggestion(dto);
                var misses = EvidenceChecker.Missing(suggestion.Evidence, sources);
                attempts.Add(new AttemptLog(call, startedAt, system, Transcript(request), raw, true, [], misses));
                return new ExtractionOutcome(suggestion, misses, attempts);
            }
            attempts.Add(new AttemptLog(call, startedAt, system, Transcript(request), raw, dto is not null, errors, []));
            request = request.WithRetry(raw.Text,
                $"That answer is not valid: {string.Join("; ", errors.Take(5))}. Answer again with only the JSON object.");
        }
        return new ExtractionOutcome(null, [], attempts);
    }

    /// <summary>The user message: policy context, narrative and documents wrapped as data, documents within a character budget.</summary>
    public static string BuildUserMessage(ExtractionInput input, int maxDocumentChars)
    {
        ArgumentNullException.ThrowIfNull(input);
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"<policy product=\"{input.Product.ToString().ToLowerInvariant()}\" period=\"{input.Period.Start:yyyy-MM-dd}..{input.Period.End:yyyy-MM-dd}\" />\n");
        sb.Append("<narrative>\n").Append(Escape(input.Narrative, "narrative")).Append("\n</narrative>\n");
        var budget = maxDocumentChars;
        foreach (var doc in input.Documents)
        {
            var text = doc.Text;
            if (text.Length > budget)
            {
                text = text[..Math.Max(0, budget)] + TruncatedText;
            }
            budget = Math.Max(0, budget - doc.Text.Length);
            var name = new string([.. doc.Name.Where(c => c is not ('"' or '<' or '>' or '\n' or '\r'))]);
            sb.Append(CultureInfo.InvariantCulture, $"<document name=\"{name}\">\n").Append(Escape(text, "document")).Append("\n</document>\n");
        }
        sb.Append("Return the JSON object only.");
        return sb.ToString();
    }

    /// <summary>A closing tag inside the data can't end the data block.</summary>
    private static string Escape(string text, string tag) => text.Replace($"</{tag}", $"</ {tag}", StringComparison.OrdinalIgnoreCase);

    private static string Transcript(LlmRequest request) =>
        string.Join("\n\n", request.Messages.Select(m => m.Role == LlmRole.User ? m.Content : "[assistant]\n" + m.Content));

}

/// <summary>The model was unreachable during extraction; carries the attempts made so far (for the run log).</summary>
public sealed class ExtractionUnavailableException(string message, IReadOnlyList<AttemptLog> attempts, Exception inner)
    : Exception(message, inner)
{
    public IReadOnlyList<AttemptLog> Attempts { get; } = attempts;
}
