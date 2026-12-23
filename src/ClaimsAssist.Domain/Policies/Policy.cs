using ClaimsAssist.Domain.Common;

namespace ClaimsAssist.Domain.Policies;

/// <summary>An insurance policy (synthetic, seeded). Claims are checked against it by the triage rules.</summary>
public sealed class Policy
{
    public Policy(
        Guid id,
        string number,
        string holderName,
        string holderEmail,
        Product product,
        PolicyPeriod period,
        Money coverageLimit,
        Money deductible,
        IReadOnlyCollection<LossType> coveredLossTypes,
        PolicyStatus status = PolicyStatus.Active)
    {
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(coveredLossTypes);
        if (string.IsNullOrWhiteSpace(number))
        {
            throw new DomainValidationException("a policy needs a number");
        }
        if (coverageLimit.Currency != deductible.Currency)
        {
            throw new DomainValidationException("coverage limit and deductible must use the same currency");
        }
        Id = id;
        Number = number;
        HolderName = holderName;
        HolderEmail = holderEmail;
        Product = product;
        Period = period;
        CoverageLimit = coverageLimit;
        Deductible = deductible;
        CoveredLossTypes = coveredLossTypes;
        Status = status;
    }

    public Guid Id { get; }

    public string Number { get; }

    public string HolderName { get; }

    public string HolderEmail { get; }

    public Product Product { get; }

    public PolicyPeriod Period { get; }

    public Money CoverageLimit { get; }

    public Money Deductible { get; }

    public IReadOnlyCollection<LossType> CoveredLossTypes { get; }

    public PolicyStatus Status { get; }

    /// <summary>A claim can be reported on any non-cancelled policy; whether the incident falls in the
    /// period is a triage question (an expired policy still covers incidents inside its period).</summary>
    public bool AcceptsClaims => Status == PolicyStatus.Active;

    public bool Covers(LossType lossType) => CoveredLossTypes.Contains(lossType);
}
