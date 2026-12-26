using System.Globalization;
using ClaimsAssist.Domain.Common;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Domain.Claims;

/// <summary>
/// The claim aggregate and its state machine :
/// <code>
/// Submitted → Processing → FastTrack | NeedsReview | (retry → Submitted) | ExtractionFailed
/// FastTrack | NeedsReview → Approved | Rejected | InfoRequested   (adjuster decision)
/// ExtractionFailed | FastTrack | NeedsReview | InfoRequested → Submitted   (reprocess)
/// </code>
/// Every transition checks the current status and records an audit event; the repository persists the
/// pending events together with the claim.
/// </summary>
public sealed class Claim
{
    public const int MinNarrativeLength = 20;
    public const int MaxNarrativeLength = 8000;

    private readonly List<ClaimEvent> _pendingEvents = [];

    private Claim(Guid id, ClaimNumber number, Guid policyId, DateTimeOffset reportedAt, string narrative, IReadOnlyList<string> documentIds)
    {
        Id = id;
        Number = number;
        PolicyId = policyId;
        ReportedAt = reportedAt;
        Narrative = narrative;
        DocumentIds = documentIds;
    }

    public Guid Id { get; }

    public ClaimNumber Number { get; }

    public Guid PolicyId { get; }

    public DateTimeOffset ReportedAt { get; }

    public string Narrative { get; }

    public IReadOnlyList<string> DocumentIds { get; }

    public ClaimStatus Status { get; private set; } = ClaimStatus.Submitted;

    public ClaimSuggestion? Suggestion { get; private set; }

    public TriageResult? Triage { get; private set; }

    public FinalClaimFields? Final { get; private set; }

    public int ProcessingAttempts { get; private set; }

    public DateTimeOffset? LeaseUntil { get; private set; }

    public string? LastError { get; private set; }

    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNote { get; private set; }

    /// <summary>Optimistic concurrency token from the store (Postgres <c>xmin</c>); 0 for a new claim.</summary>
    public uint Version { get; private set; }

    public IReadOnlyList<ClaimEvent> PendingEvents => _pendingEvents;

    public static Claim Submit(
        Guid id, ClaimNumber number, Policy policy, string narrative, IReadOnlyList<string> documentIds, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(documentIds);
        var text = (narrative ?? string.Empty).Trim();
        if (text.Length is < MinNarrativeLength or > MaxNarrativeLength)
        {
            throw new DomainValidationException(
                $"the description must be {MinNarrativeLength}–{MaxNarrativeLength} characters (got {text.Length})");
        }
        if (!policy.AcceptsClaims)
        {
            throw new DomainValidationException($"policy {policy.Number} is {policy.Status.ToString().ToLowerInvariant()} and accepts no claims");
        }
        var claim = new Claim(id, number, policy.Id, now, text, documentIds);
        claim.Record(now, Actors.System, ClaimEventTypes.Submitted, new()
        {
            ["claimNumber"] = number.Value,
            ["policyNumber"] = policy.Number,
            ["documents"] = documentIds.Count.ToString(CultureInfo.InvariantCulture),
        });
        return claim;
    }

    /// <summary>Leased by the worker. Also allowed on a <c>Processing</c> claim whose lease expired (a crashed worker).</summary>
    public void StartProcessing(DateTimeOffset now, DateTimeOffset leaseUntil)
    {
        var expired = Status == ClaimStatus.Processing && LeaseUntil < now;
        if (Status != ClaimStatus.Submitted && !expired)
        {
            throw new InvalidTransitionException(Status.ToString(), "start processing");
        }
        Status = ClaimStatus.Processing;
        ProcessingAttempts++;
        LeaseUntil = leaseUntil;
        Record(now, Actors.System, ClaimEventTypes.ProcessingStarted, new()
        {
            ["attempt"] = ProcessingAttempts.ToString(CultureInfo.InvariantCulture),
            ["reclaimedExpiredLease"] = expired ? "true" : null,
        });
    }

    /// <summary>The AI suggestion passed validation and triage routed it.</summary>
    public void RecordSuggestion(ClaimSuggestion suggestion, TriageResult triage, IReadOnlyDictionary<string, string?> aiDetails, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        ArgumentNullException.ThrowIfNull(triage);
        ArgumentNullException.ThrowIfNull(aiDetails);
        Require(ClaimStatus.Processing, "record a suggestion for");
        Suggestion = suggestion;
        Triage = triage;
        LastError = null;
        LeaseUntil = null;
        Status = triage.Outcome == TriageOutcome.FastTrack ? ClaimStatus.FastTrack : ClaimStatus.NeedsReview;
        Record(now, Actors.Ai, ClaimEventTypes.AiExtracted, new Dictionary<string, string?>(aiDetails));
        Record(now, Actors.System, ClaimEventTypes.Triaged, new()
        {
            ["outcome"] = triage.Outcome.ToString(),
            ["reasons"] = string.Join(",", triage.Reasons.Select(r => r.Code)),
        });
    }

    /// <summary>The attempt failed. Back to <c>Submitted</c> for another try, or <c>ExtractionFailed</c> at the limit.</summary>
    public void FailExtraction(string reason, int maxAttempts, DateTimeOffset now)
    {
        Require(ClaimStatus.Processing, "fail the extraction of");
        LastError = reason;
        LeaseUntil = null;
        var final = ProcessingAttempts >= maxAttempts;
        Status = final ? ClaimStatus.ExtractionFailed : ClaimStatus.Submitted;
        Record(now, Actors.Ai, ClaimEventTypes.AiFailed, new()
        {
            ["attempt"] = ProcessingAttempts.ToString(CultureInfo.InvariantCulture),
            ["reason"] = reason,
            ["final"] = final ? "true" : "false",
        });
    }

    /// <summary>
    /// The AI could not be reached: back to <c>Submitted</c> without using up an attempt, so a stopped model
    /// never fails claims. No audit event (the worker retries with back-off; each try is in <c>ai_runs</c>).
    /// </summary>
    public void Postpone(string reason)
    {
        Require(ClaimStatus.Processing, "postpone");
        Status = ClaimStatus.Submitted;
        ProcessingAttempts = Math.Max(0, ProcessingAttempts - 1);
        LeaseUntil = null;
        LastError = reason;
    }

    /// <summary>The adjuster's decision. Edits to the suggested fields are recorded one event per field.</summary>
    public void Decide(ReviewDecision decision, string adjuster, FinalClaimFields fields, string? note, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (Status is not (ClaimStatus.FastTrack or ClaimStatus.NeedsReview))
        {
            throw new InvalidTransitionException(Status.ToString(), "decide");
        }
        if (string.IsNullOrWhiteSpace(adjuster))
        {
            throw new DomainValidationException("a decision needs the adjuster's name");
        }
        if (decision != ReviewDecision.Approve && string.IsNullOrWhiteSpace(note))
        {
            throw new DomainValidationException($"'{decision}' needs a note for the customer file");
        }
        foreach (var (field, oldValue, newValue) in Changes(Suggestion, fields))
        {
            Record(now, adjuster, ClaimEventTypes.FieldEdited, new() { ["field"] = field, ["old"] = oldValue, ["new"] = newValue });
        }
        Final = fields;
        DecidedBy = adjuster.Trim();
        DecidedAt = now;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Status = decision switch
        {
            ReviewDecision.Approve => ClaimStatus.Approved,
            ReviewDecision.Reject => ClaimStatus.Rejected,
            _ => ClaimStatus.InfoRequested,
        };
        Record(now, DecidedBy, ClaimEventTypes.Decided, new() { ["decision"] = decision.ToString(), ["note"] = DecisionNote });
    }

    /// <summary>Run the AI again (after a failure, a prompt change, or new information).</summary>
    public void RequestReprocess(string actor, DateTimeOffset now)
    {
        if (Status is not (ClaimStatus.ExtractionFailed or ClaimStatus.FastTrack or ClaimStatus.NeedsReview or ClaimStatus.InfoRequested))
        {
            throw new InvalidTransitionException(Status.ToString(), "reprocess");
        }
        var from = Status;
        Status = ClaimStatus.Submitted;
        ProcessingAttempts = 0;
        LeaseUntil = null;
        LastError = null;
        Record(now, actor, ClaimEventTypes.ReprocessRequested, new() { ["from"] = from.ToString() });
    }

    /// <summary>Called by the repository after the pending events were written.</summary>
    public void MarkPersisted(uint version)
    {
        _pendingEvents.Clear();
        Version = version;
    }

    /// <summary>Rebuilds a stored claim (repository only; no events, no checks).</summary>
    public static Claim Restore(ClaimSnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new Claim(s.Id, s.Number, s.PolicyId, s.ReportedAt, s.Narrative, s.DocumentIds)
        {
            Status = s.Status,
            Suggestion = s.Suggestion,
            Triage = s.Triage,
            Final = s.Final,
            ProcessingAttempts = s.ProcessingAttempts,
            LeaseUntil = s.LeaseUntil,
            LastError = s.LastError,
            DecidedBy = s.DecidedBy,
            DecidedAt = s.DecidedAt,
            DecisionNote = s.DecisionNote,
            Version = s.Version,
        };
    }

    private void Require(ClaimStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidTransitionException(Status.ToString(), action);
        }
    }

    private void Record(DateTimeOffset at, string actor, string type, Dictionary<string, string?> data) =>
        _pendingEvents.Add(new ClaimEvent(at, actor, type, data.Where(kv => kv.Value is not null).ToDictionary()));

    private static IEnumerable<(string Field, string? Old, string? New)> Changes(ClaimSuggestion? s, FinalClaimFields f)
    {
        static string? D(DateOnly? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        static string? M(decimal? m) => m?.ToString("0.00", CultureInfo.InvariantCulture);
        static string? B(bool? b) => b is null ? null : b.Value ? "true" : "false";
        var pairs = new (string, string?, string?)[]
        {
            ("incidentDate", D(s?.IncidentDate), D(f.IncidentDate)),
            ("incidentLocation", s?.IncidentLocation, f.IncidentLocation),
            ("lossType", s?.LossType.ToString(), f.LossType?.ToString()),
            ("estimatedAmount", M(s?.EstimatedAmount), M(f.EstimatedAmount)),
            ("currency", s?.Currency, f.Currency),
            ("injuriesReported", B(s?.InjuriesReported), B(f.InjuriesReported)),
        };
        return pairs.Where(p => !string.Equals(p.Item2, p.Item3, StringComparison.Ordinal));
    }
}

/// <summary>The stored state of a claim, for <see cref="Claim.Restore"/>.</summary>
public sealed record ClaimSnapshot(
    Guid Id,
    ClaimNumber Number,
    Guid PolicyId,
    DateTimeOffset ReportedAt,
    string Narrative,
    IReadOnlyList<string> DocumentIds,
    ClaimStatus Status,
    ClaimSuggestion? Suggestion,
    TriageResult? Triage,
    FinalClaimFields? Final,
    int ProcessingAttempts,
    DateTimeOffset? LeaseUntil,
    string? LastError,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionNote,
    uint Version);
