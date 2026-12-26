using ClaimsAssist.Application.Policies;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Claims;

public sealed record ClaimQuery(IReadOnlyList<ClaimStatus>? Statuses = null, int Page = 1, int PageSize = 20)
{
    public const int MaxPageSize = 100;

    public ClaimQuery Normalised() => this with { Page = Math.Max(1, Page), PageSize = Math.Clamp(PageSize, 1, MaxPageSize) };
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

/// <summary>One row of the adjuster's queue.</summary>
public sealed record ClaimSummaryDto(
    Guid Id,
    string ClaimNumber,
    string PolicyNumber,
    Product Product,
    ClaimStatus Status,
    DateTimeOffset ReportedAt,
    string? TopReason,
    double? Confidence);

public sealed record DocumentDto(string Id, string FileName, string ContentType, long Size, int Pages, int TextChars, string Text);

public sealed record ClaimEventDto(DateTimeOffset At, string Actor, string Type, IReadOnlyDictionary<string, string?> Data);

/// <summary>Everything the claim detail screen shows.</summary>
public sealed record ClaimDetailDto(
    Guid Id,
    string ClaimNumber,
    ClaimStatus Status,
    DateTimeOffset ReportedAt,
    string Narrative,
    PolicyDto Policy,
    IReadOnlyList<DocumentDto> Documents,
    ClaimSuggestion? Suggestion,
    TriageResult? Triage,
    FinalClaimFields? Final,
    int ProcessingAttempts,
    string? LastError,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionNote,
    IReadOnlyList<ClaimEventDto> Events,
    IReadOnlyList<AiRunSummaryDto> AiRuns,
    uint Version);

/// <summary>One model call, without the prompt and the raw output (those stay in the run log).</summary>
public sealed record AiRunSummaryDto(
    int Attempt, int Call, string Provider, string Model, string PromptVersion, DateTimeOffset StartedAt, long DurationMs,
    string Outcome, IReadOnlyList<string> ValidationErrors, IReadOnlyList<string> EvidenceMisses, int InputTokens, int OutputTokens);

public sealed record SubmitClaimResult(Guid Id, string ClaimNumber, ClaimStatus Status);
