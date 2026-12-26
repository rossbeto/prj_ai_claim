using ClaimsAssist.Domain.Common;
using ClaimsAssist.Domain.Policies;
using Microsoft.EntityFrameworkCore;

namespace ClaimsAssist.Infrastructure.Persistence;

/// <summary>Synthetic policies for the demo . Upserted by number, so it is safe to run twice.</summary>
internal static class DemoSeeder
{
    private static readonly Policy[] Policies =
    [
        P("POL-MOTOR-0001", "Aisha Rahman", "aisha.demo@example.test", Product.Motor, "2026-01-01", "2026-12-31", 50_000, 500,
            LossType.MotorCollision, LossType.MotorTheft, LossType.MotorWindscreen),
        P("POL-MOTOR-0002", "Daniel Tan", "daniel.demo@example.test", Product.Motor, "2025-06-01", "2026-05-31", 30_000, 500,
            LossType.MotorCollision),
        P("POL-HOME-0001", "Priya Nair", "priya.demo@example.test", Product.Home, "2026-03-01", "2027-02-28", 300_000, 1_000,
            LossType.PropertyWater, LossType.PropertyFire, LossType.PropertyTheft),
        P("POL-HOME-0002", "Hafiz Ismail", "hafiz.demo@example.test", Product.Home, "2026-01-15", "2027-01-14", 150_000, 1_000,
            LossType.PropertyFire),
        P("POL-TRAVEL-0001", "Mei Ling Wong", "meiling.demo@example.test", Product.Travel, "2026-11-20", "2026-12-20", 20_000, 100,
            LossType.TravelBaggage, LossType.TravelMedical, LossType.TravelCancellation),
        P("POL-TRAVEL-0002", "Arjun Kumar", "arjun.demo@example.test", Product.Travel, "2026-06-01", "2027-05-31", 15_000, 100,
            LossType.TravelBaggage, LossType.TravelCancellation),
        P("POL-MOTOR-0003", "Siti Aminah", "siti.demo@example.test", Product.Motor, "2026-04-01", "2027-03-31", 40_000, 500,
            [LossType.MotorCollision, LossType.MotorWindscreen], PolicyStatus.Cancelled),
    ];


    internal static IReadOnlyList<Policy> All => Policies;

    public static async Task<int> SeedAsync(ClaimsDbContext db, CancellationToken ct)
    {
        var existing = await db.Policies.Select(p => p.PolicyNumber).ToListAsync(ct);
        var added = Policies.Where(p => !existing.Contains(p.Number)).Select(EfPolicyRepository.ToRow).ToList();
        db.Policies.AddRange(added);
        await db.SaveChangesAsync(ct);
        return added.Count;
    }

    private static Policy P(string number, string holder, string email, Product product, string start, string end,
        decimal limit, decimal deductible, params LossType[] covered) =>
        P(number, holder, email, product, start, end, limit, deductible, covered, PolicyStatus.Active);

    private static Policy P(string number, string holder, string email, Product product, string start, string end,
        decimal limit, decimal deductible, LossType[] covered, PolicyStatus status) =>
        new(DeterministicId(number), number, holder, email, product,
            new PolicyPeriod(DateOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture),
                DateOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture)),
            Money.Of(limit, "MYR"), Money.Of(deductible, "MYR"), covered, status);

    /// <summary>Stable ids, so a re-seeded database keeps the same policy ids.</summary>
    private static Guid DeterministicId(string number)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("policy:" + number));
        return new Guid(hash.AsSpan(0, 16));
    }
}
