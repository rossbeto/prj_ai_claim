using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Domain.Claims;

/// <summary>The AI's structured reading of a claim (Phase 003). Never final by itself.</summary>
public sealed record ClaimSuggestion(
    DateOnly? IncidentDate,
    string? IncidentLocation,
    LossType LossType,
    decimal? EstimatedAmount,
    string? Currency,
    string Summary,
    bool InjuriesReported,
    IReadOnlyList<string> PartiesInvolved,
    string? VehicleRegistration,
    string? PoliceReportNumber,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> FraudIndicators,
    IReadOnlyList<Evidence> Evidence,
    double Confidence);

/// <summary>A verbatim quote from the narrative or a document that supports one extracted field.</summary>
public sealed record Evidence(string Field, string Quote);

/// <summary>The outcome of the deterministic triage rules (Phase 003) with stable reason codes.</summary>
public sealed record TriageResult(TriageOutcome Outcome, IReadOnlyList<TriageReason> Reasons);

public sealed record TriageReason(string Code, string Message);

/// <summary>The fields an adjuster confirmed (or corrected) when deciding.</summary>
public sealed record FinalClaimFields(
    DateOnly? IncidentDate,
    string? IncidentLocation,
    LossType? LossType,
    decimal? EstimatedAmount,
    string? Currency,
    bool? InjuriesReported);
