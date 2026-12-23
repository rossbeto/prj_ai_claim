namespace ClaimsAssist.Domain.Claims;

/// <summary>The claim lifecycle.</summary>
public enum ClaimStatus
{
    Submitted,
    Processing,
    FastTrack,
    NeedsReview,
    ExtractionFailed,
    Approved,
    Rejected,
    InfoRequested,
}

public enum ReviewDecision
{
    Approve,
    Reject,
    RequestInfo,
}

public enum TriageOutcome
{
    FastTrack,
    NeedsReview,
}
