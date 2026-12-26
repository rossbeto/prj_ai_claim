using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Domain.Triage;

/// <summary>
/// Pure routing rules (D-25): any reason means a person must look (NeedsReview); none means FastTrack.
/// The AI only supplies facts; it never decides the route.
/// </summary>
public static class TriagePolicy
{
    public static TriageResult Evaluate(
        Policy policy,
        DateTimeOffset reportedAt,
        ClaimSuggestion s,
        IReadOnlyCollection<string> evidenceMisses,
        IReadOnlyCollection<string> instructionPhrases,
        TriageSettings cfg)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(evidenceMisses);
        ArgumentNullException.ThrowIfNull(instructionPhrases);
        ArgumentNullException.ThrowIfNull(cfg);

        var reasons = new List<TriageReason>();
        var missing = new List<string>();
        var reportedOn = DateOnly.FromDateTime(reportedAt.UtcDateTime);

        if (instructionPhrases.Count > 0)
        {
            reasons.Add(TriageReasons.Instructions(instructionPhrases));
        }
        if (s.Confidence < cfg.MinConfidence)
        {
            reasons.Add(TriageReasons.LowConfidenceOf(s.Confidence, cfg.MinConfidence));
        }
        if (s.IncidentDate is { } d)
        {
            if (d > reportedOn)
            {
                reasons.Add(TriageReasons.FutureDate(d));
            }
            else if (!policy.Period.Contains(d))
            {
                reasons.Add(TriageReasons.Outside(d, policy.Period));
            }
            var days = reportedOn.DayNumber - d.DayNumber;
            if (days > cfg.LateReportingDays)
            {
                reasons.Add(TriageReasons.Late(days, cfg.LateReportingDays));
            }
        }
        else
        {
            missing.Add("incident date");
        }
        if (!policy.Covers(s.LossType))
        {
            reasons.Add(TriageReasons.NotCovered(s.LossType, policy.Product));
        }
        if (s.EstimatedAmount is { } amount)
        {
            var currency = s.Currency ?? policy.CoverageLimit.Currency;
            if (!string.Equals(currency, policy.CoverageLimit.Currency, StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add(TriageReasons.Currency(currency, policy.CoverageLimit.Currency));
            }
            else if (amount > policy.CoverageLimit.Amount)
            {
                reasons.Add(TriageReasons.OverCoverage(amount, policy.CoverageLimit));
            }
            else if (amount > cfg.FastTrackMaxAmount)
            {
                reasons.Add(TriageReasons.OverFastTrack(amount, cfg.FastTrackMaxAmount, currency));
            }
        }
        else
        {
            missing.Add("estimated amount");
        }
        if (s.InjuriesReported)
        {
            reasons.Add(TriageReasons.Injury());
        }
        if (s.FraudIndicators.Count > 0)
        {
            reasons.Add(TriageReasons.Fraud(s.FraudIndicators));
        }
        if (evidenceMisses.Count > 0)
        {
            reasons.Add(TriageReasons.Evidence(evidenceMisses));
        }
        missing.AddRange(s.MissingInformation.Where(m => !missing.Contains(m, StringComparer.OrdinalIgnoreCase)));
        if (missing.Count > 0)
        {
            reasons.Add(TriageReasons.Missing(missing));
        }
        return new TriageResult(reasons.Count == 0 ? TriageOutcome.FastTrack : TriageOutcome.NeedsReview, reasons);
    }
}
