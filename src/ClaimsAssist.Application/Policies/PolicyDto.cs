using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Policies;

public sealed record PolicyDto(
    Guid Id,
    string PolicyNumber,
    string HolderName,
    Product Product,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal CoverageLimit,
    decimal Deductible,
    string Currency,
    IReadOnlyList<LossType> CoveredLossTypes,
    PolicyStatus Status)
{
    public static PolicyDto From(Policy p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(p.Id, p.Number, p.HolderName, p.Product, p.Period.Start, p.Period.End, p.CoverageLimit.Amount,
            p.Deductible.Amount, p.CoverageLimit.Currency, [.. p.CoveredLossTypes], p.Status);
    }
}
