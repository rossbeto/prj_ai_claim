namespace ClaimsAssist.Infrastructure.Persistence;

// Persistence models: the shape of the tables. Repositories map them to and from the domain.
// JSON columns are stored as jsonb strings serialised by the repository (explicit, provider-independent).

internal sealed class PolicyRow
{
    public Guid Id { get; set; }
    public string PolicyNumber { get; set; } = "";
    public string HolderName { get; set; } = "";
    public string HolderEmail { get; set; } = "";
    public string Product { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal CoverageLimit { get; set; }
    public decimal Deductible { get; set; }
    public string Currency { get; set; } = "";
    public List<string> CoveredLossTypes { get; set; } = [];
    public string Status { get; set; } = "";
}

internal sealed class ClaimRow
{
    public Guid Id { get; set; }
    public string ClaimNumber { get; set; } = "";
    public Guid PolicyId { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset ReportedAt { get; set; }
    public string Narrative { get; set; } = "";
    public List<string> DocumentIds { get; set; } = [];
    public string? Suggestion { get; set; }
    public string? TriageOutcome { get; set; }
    public string? Triage { get; set; }
    public string? Final { get; set; }
    public int ProcessingAttempts { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public string? LastError { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public uint Version { get; set; }
}

internal sealed class ClaimEventRow
{
    public long Id { get; set; }
    public Guid ClaimId { get; set; }
    public DateTimeOffset At { get; set; }
    public string Actor { get; set; } = "";
    public string Type { get; set; } = "";
    public string Data { get; set; } = "{}";
}
