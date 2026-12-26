using System.Globalization;
using ClaimsAssist.Application.Extraction;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Privacy;
using ClaimsAssist.Domain.Triage;

namespace ClaimsAssist.Application.Processing;

public sealed record ProcessingSettings(TimeSpan LeaseFor, int MaxAttempts = 3)
{
    public static ProcessingSettings Default { get; } = new(TimeSpan.FromMinutes(10));
}

public enum ProcessResult { Idle, Processed, Failed, Unavailable }

/// <summary>What happened, for the worker's log line (no claim content).</summary>
public sealed record ProcessOutcome(ProcessResult Result, string? ClaimNumber = null, ClaimStatus? Status = null, string? Detail = null)
{
    public static ProcessOutcome Idle { get; } = new(ProcessResult.Idle);
}

/// <summary>
/// One step of the worker: lease → extract → triage → save (D-27). The model suggests, the rules route.
/// Every model call is logged (redacted) in the AI run log.
/// </summary>
public sealed class ProcessNextClaim(
    IClaimRepository claims,
    IPolicyRepository policies,
    IDocumentStore documents,
    ClaimExtractor extractor,
    IAiRunLog runLog,
    TriageSettings triage,
    ProcessingSettings settings,
    TimeProvider time)
{
    public async Task<ProcessOutcome> HandleAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var claim = await claims.TryLeaseNextAsync(now, now + settings.LeaseFor, ct);
        if (claim is null)
        {
            return ProcessOutcome.Idle;
        }
        var policy = await policies.GetAsync(claim.PolicyId, ct)
            ?? throw new InvalidOperationException($"claim {claim.Number} refers to a missing policy");
        var docs = await documents.ListAsync(claim.Id, ct);
        var input = new ExtractionInput(policy.Product, policy.Period, claim.Narrative, [.. docs.Select(d => new SourceDocument(d.FileName, d.Text))]);

        ExtractionOutcome outcome;
        try
        {
            outcome = await extractor.ExtractAsync(input, ct);
        }
        catch (ExtractionUnavailableException ex)
        {
            await LogAsync(claim, ex.Attempts, AiRunOutcomes.Unavailable, ct);
            claim.Postpone("AI unavailable: " + ex.Message);
            await claims.SaveAsync(claim, ct);
            return new ProcessOutcome(ProcessResult.Unavailable, claim.Number.Value, claim.Status, ex.Message);
        }

        var done = time.GetUtcNow();
        if (outcome.Suggestion is null)
        {
            await LogAsync(claim, outcome.Attempts, AiRunOutcomes.Invalid, ct);
            var firstErrors = string.Join("; ", outcome.Attempts[^1].Errors.Take(3));
            claim.FailExtraction($"invalid AI output after {outcome.Attempts.Count} calls: {firstErrors}", settings.MaxAttempts, done);
            await claims.SaveAsync(claim, ct);
            return new ProcessOutcome(ProcessResult.Failed, claim.Number.Value, claim.Status, firstErrors);
        }

        await LogAsync(claim, outcome.Attempts, AiRunOutcomes.Ok, ct);
        var phrases = InstructionDetector.Find([claim.Narrative, .. docs.Select(d => d.Text)]);
        var result = TriagePolicy.Evaluate(policy, claim.ReportedAt, outcome.Suggestion, outcome.EvidenceMisses, phrases, triage);
        var last = outcome.Attempts[^1].Raw!;
        claim.RecordSuggestion(outcome.Suggestion, result, new Dictionary<string, string?>
        {
            ["provider"] = extractor.Provider,
            ["model"] = last.Model,
            ["promptVersion"] = PromptCatalog.ExtractPromptVersion,
            ["schemaVersion"] = ExtractionSchema.Version,
            ["calls"] = Invariant(outcome.Attempts.Count),
            ["durationMs"] = Invariant((long)outcome.Attempts.Sum(a => a.Raw?.Duration.TotalMilliseconds ?? 0)),
            ["inputTokens"] = Invariant(outcome.Attempts.Sum(a => a.Raw?.InputTokens ?? 0)),
            ["outputTokens"] = Invariant(outcome.Attempts.Sum(a => a.Raw?.OutputTokens ?? 0)),
            ["confidence"] = outcome.Suggestion.Confidence.ToString("0.00", CultureInfo.InvariantCulture),
            ["evidenceMisses"] = outcome.EvidenceMisses.Count > 0 ? string.Join(",", outcome.EvidenceMisses) : null,
        }, done);
        await claims.SaveAsync(claim, ct);
        return new ProcessOutcome(ProcessResult.Processed, claim.Number.Value, claim.Status,
            string.Join(",", result.Reasons.Select(r => r.Code)));
    }

    private async Task LogAsync(Claim claim, IReadOnlyList<AttemptLog> attempts, string finalOutcome, CancellationToken ct)
    {
        foreach (var a in attempts)
        {
            var outcome = a == attempts[^1] ? finalOutcome : AiRunOutcomes.Invalid;
            await runLog.AddAsync(new AiRunRecord(
                claim.Id, claim.ProcessingAttempts, a.Call, extractor.Provider, a.Raw?.Model ?? extractor.Model,
                PromptCatalog.ExtractPromptVersion, ExtractionSchema.Version, a.StartedAt, (long)(a.Raw?.Duration.TotalMilliseconds ?? 0),
                PiiRedactor.RedactText(a.System), PiiRedactor.RedactText(a.User),
                a.Raw is null ? null : PiiRedactor.RedactText(a.Raw.Text),
                a.ParsedOk, a.Errors, a.EvidenceMisses, a.Raw?.InputTokens ?? 0, a.Raw?.OutputTokens ?? 0, outcome), ct);
        }
    }

    private static string Invariant(long value) => value.ToString(CultureInfo.InvariantCulture);
}
