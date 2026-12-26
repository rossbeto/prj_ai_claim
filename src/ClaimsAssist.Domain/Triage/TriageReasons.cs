using System.Globalization;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Common;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Domain.Triage;

/// <summary>Stable reason codes (used by the UI, tests and the eval) with an English message.</summary>
public static class TriageReasons
{
    public const string LowConfidence = "LOW_CONFIDENCE";
    public const string FutureIncidentDate = "FUTURE_INCIDENT_DATE";
    public const string OutsidePolicyPeriod = "OUTSIDE_POLICY_PERIOD";
    public const string LateReporting = "LATE_REPORTING";
    public const string LossTypeNotCovered = "LOSS_TYPE_NOT_COVERED";
    public const string CurrencyMismatch = "CURRENCY_MISMATCH";
    public const string AmountOverCoverage = "AMOUNT_OVER_COVERAGE";
    public const string AmountOverFastTrack = "AMOUNT_OVER_FAST_TRACK";
    public const string InjuryReported = "INJURY_REPORTED";
    public const string FraudIndicator = "FRAUD_INDICATOR";
    public const string EvidenceNotFound = "EVIDENCE_NOT_FOUND";
    public const string MissingInformation = "MISSING_INFORMATION";
    public const string InstructionsInDocument = "INSTRUCTIONS_IN_DOCUMENT";

    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    internal static TriageReason LowConfidenceOf(double value, double min) =>
        new(LowConfidence, string.Format(C, "AI confidence {0:0.00} is below {1:0.00}", value, min));

    internal static TriageReason FutureDate(DateOnly d) =>
        new(FutureIncidentDate, $"the incident date {Iso(d)} is in the future");

    internal static TriageReason Outside(DateOnly d, PolicyPeriod p) =>
        new(OutsidePolicyPeriod, $"the incident date {Iso(d)} is outside the policy period {Iso(p.Start)}..{Iso(p.End)}");

    internal static TriageReason Late(int days, int max) =>
        new(LateReporting, string.Format(C, "reported {0} days after the incident (more than {1})", days, max));

    internal static TriageReason NotCovered(LossType t, Product p) =>
        new(LossTypeNotCovered, $"{t} is not covered by this {p.ToString().ToLowerInvariant()} policy");

    internal static TriageReason Currency(string claimed, string policy) =>
        new(CurrencyMismatch, $"the amount is in {claimed}, the policy is in {policy}");

    internal static TriageReason OverCoverage(decimal a, Money limit) =>
        new(AmountOverCoverage, string.Format(C, "estimated {0} {1:N2} is over the coverage limit {2:N2}", limit.Currency, a, limit.Amount));

    internal static TriageReason OverFastTrack(decimal a, decimal max, string currency) =>
        new(AmountOverFastTrack, string.Format(C, "estimated {0} {1:N2} is over the fast-track limit {2:N2}", currency, a, max));

    internal static TriageReason Injury() => new(InjuryReported, "injuries are reported");

    internal static TriageReason Fraud(IEnumerable<string> items) => new(FraudIndicator, "possible inconsistency: " + string.Join("; ", items));

    internal static TriageReason Evidence(IEnumerable<string> fields) =>
        new(EvidenceNotFound, "the quotes for these fields were not found in the sources: " + string.Join(", ", fields));

    internal static TriageReason Missing(IEnumerable<string> items) => new(MissingInformation, "missing: " + string.Join(", ", items));

    internal static TriageReason Instructions(IEnumerable<string> phrases) =>
        new(InstructionsInDocument, "a source contains instructions aimed at the AI: \"" + string.Join("\", \"", phrases) + "\"");

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", C);
}
