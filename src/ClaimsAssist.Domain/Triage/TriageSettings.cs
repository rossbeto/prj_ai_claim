namespace ClaimsAssist.Domain.Triage;

/// <summary>Thresholds for the triage rules (config section <c>Triage</c>).</summary>
public sealed record TriageSettings(double MinConfidence = 0.7, decimal FastTrackMaxAmount = 5_000m, int LateReportingDays = 30);
