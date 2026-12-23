using ClaimsAssist.Application.Policies;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Common;
using ClaimsAssist.Domain.Policies;
using Microsoft.EntityFrameworkCore;

namespace ClaimsAssist.Infrastructure.Persistence;

internal sealed class EfPolicyRepository(ClaimsDbContext db) : IPolicyRepository
{
    public async Task<Policy?> GetByNumberAsync(string number, CancellationToken ct)
    {
        var row = await db.Policies.AsNoTracking().SingleOrDefaultAsync(p => p.PolicyNumber == number, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Policy?> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Policies.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<PolicyDto>> SearchAsync(string search, int limit, CancellationToken ct)
    {
        var pattern = EscapeLike(search) + "%";
        var rows = await db.Policies.AsNoTracking()
            .Where(p => EF.Functions.ILike(p.PolicyNumber, pattern, "\\") || EF.Functions.ILike(p.HolderName, pattern, "\\"))
            .OrderBy(p => p.PolicyNumber)
            .Take(limit)
            .ToListAsync(ct);
        return [.. rows.Select(r => PolicyDto.From(ToDomain(r)))];
    }

    internal static Policy ToDomain(PolicyRow r) =>
        new(r.Id, r.PolicyNumber, r.HolderName, r.HolderEmail, Enum.Parse<Product>(r.Product),
            new PolicyPeriod(r.PeriodStart, r.PeriodEnd), new Money(r.CoverageLimit, r.Currency), new Money(r.Deductible, r.Currency),
            [.. r.CoveredLossTypes.Select(Enum.Parse<LossType>)], Enum.Parse<PolicyStatus>(r.Status));

    internal static PolicyRow ToRow(Policy p) => new()
    {
        Id = p.Id,
        PolicyNumber = p.Number,
        HolderName = p.HolderName,
        HolderEmail = p.HolderEmail,
        Product = p.Product.ToString(),
        PeriodStart = p.Period.Start,
        PeriodEnd = p.Period.End,
        CoverageLimit = p.CoverageLimit.Amount,
        Deductible = p.Deductible.Amount,
        Currency = p.CoverageLimit.Currency,
        CoveredLossTypes = [.. p.CoveredLossTypes.Select(t => t.ToString())],
        Status = p.Status.ToString(),
    };

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
