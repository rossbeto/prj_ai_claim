namespace ClaimsAssist.Application.Ports;

/// <summary>One record per model call (MongoDB <c>ai_runs</c>, redacted, expires after the retention period).</summary>
public interface IAiRunLog
{
    Task AddAsync(AiRunRecord run, CancellationToken ct);

    Task<IReadOnlyList<AiRunRecord>> ListAsync(Guid claimId, CancellationToken ct);
}

public static class AiRunOutcomes
{
    public const string Ok = "ok";
    public const string Invalid = "invalid";
    public const string Unavailable = "unavailable";
}

public sealed record AiRunRecord(
    Guid ClaimId,
    int Attempt,
    int Call,
    string Provider,
    string Model,
    string PromptVersion,
    string SchemaVersion,
    DateTimeOffset StartedAt,
    long DurationMs,
    string InputSystem,
    string InputUser,
    string? RawOutput,
    bool ParsedOk,
    IReadOnlyList<string> ValidationErrors,
    IReadOnlyList<string> EvidenceMisses,
    int InputTokens,
    int OutputTokens,
    string Outcome);
