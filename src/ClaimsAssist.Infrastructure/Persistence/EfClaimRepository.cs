using ClaimsAssist.Application.Claims;
using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;
using Microsoft.EntityFrameworkCore;

namespace ClaimsAssist.Infrastructure.Persistence;

internal sealed class EfClaimRepository(ClaimsDbContext db) : IClaimRepository
{
    public async Task<long> NextSequenceAsync(CancellationToken ct) =>
        await db.Database.SqlQueryRaw<long>($"SELECT nextval('{ClaimsDbContext.ClaimNumberSequence}') AS \"Value\"").SingleAsync(ct);

    public async Task AddAsync(Claim claim, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var row = new ClaimRow { Id = claim.Id };
        Map(claim, row);
        db.Claims.Add(row);
        AddEvents(claim);
        await db.SaveChangesAsync(ct);   // one implicit transaction: the claim and its events
        claim.MarkPersisted(row.Version);
        db.ChangeTracker.Clear();
    }

    public async Task<Claim?> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<Claim?> TryLeaseNextAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Another worker's locked row is skipped, not waited for; an expired lease is a crashed worker's claim.
        var rows = await db.Claims.FromSql($"""
            SELECT *, xmin FROM claims
            WHERE status = 'Submitted' OR (status = 'Processing' AND lease_until < {now})
            ORDER BY reported_at
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (rows.Count == 0)
        {
            await tx.RollbackAsync(ct);
            return null;
        }
        var row = rows[0];
        var claim = ToDomain(row);
        claim.StartProcessing(now, leaseUntil);
        Map(claim, row);
        AddEvents(claim);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        claim.MarkPersisted(row.Version);
        db.ChangeTracker.Clear();
        return claim;
    }

    public async Task SaveAsync(Claim claim, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var row = await db.Claims.SingleOrDefaultAsync(c => c.Id == claim.Id, ct)
            ?? throw new NotFoundException("claim", claim.Id.ToString());
        db.Entry(row).Property(r => r.Version).OriginalValue = claim.Version;   // the version the caller read
        Map(claim, row);
        // Always send the UPDATE (… WHERE xmin = @read): a stale write whose values happen to equal the
        // winner's would otherwise skip the version check and only append its events.
        db.Entry(row).Property(r => r.Status).IsModified = true;
        AddEvents(claim);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new ConcurrencyConflictException($"claim {claim.Number} was changed by someone else");
        }
        claim.MarkPersisted(row.Version);
        db.ChangeTracker.Clear();
    }

    public async Task<PagedResult<ClaimSummaryDto>> ListAsync(ClaimQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var claims = db.Claims.AsNoTracking();
        if (query.Statuses is { Count: > 0 } statuses)
        {
            var names = statuses.Select(s => s.ToString()).ToList();
            claims = claims.Where(c => names.Contains(c.Status));
        }
        var total = await claims.CountAsync(ct);
        var rows = await claims
            .Join(db.Policies, c => c.PolicyId, p => p.Id, (c, p) => new { c, p.PolicyNumber, p.Product })
            .OrderByDescending(x => x.c.ReportedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);
        var items = rows.Select(x =>
        {
            var triage = Json.Read<TriageResult>(x.c.Triage);
            var suggestion = Json.Read<ClaimSuggestion>(x.c.Suggestion);
            return new ClaimSummaryDto(x.c.Id, x.c.ClaimNumber, x.PolicyNumber, Enum.Parse<Product>(x.Product),
                Enum.Parse<ClaimStatus>(x.c.Status), x.c.ReportedAt, (triage?.Reasons is [var first, ..] ? first.Message : null), suggestion?.Confidence);
        }).ToList();
        return new PagedResult<ClaimSummaryDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<IReadOnlyList<ClaimEvent>> EventsAsync(Guid claimId, CancellationToken ct)
    {
        var rows = await db.ClaimEvents.AsNoTracking().Where(e => e.ClaimId == claimId).OrderBy(e => e.Id).ToListAsync(ct);
        return [.. rows.Select(e => new ClaimEvent(e.At, e.Actor, e.Type, Json.Read<Dictionary<string, string?>>(e.Data) ?? []))];
    }

    private void AddEvents(Claim claim) =>
        db.ClaimEvents.AddRange(claim.PendingEvents.Select(e => new ClaimEventRow
        {
            ClaimId = claim.Id,
            At = e.At,
            Actor = e.Actor,
            Type = e.Type,
            Data = Json.Write(e.Data) ?? "{}",
        }));

    private static void Map(Claim c, ClaimRow r)
    {
        r.ClaimNumber = c.Number.Value;
        r.PolicyId = c.PolicyId;
        r.Status = c.Status.ToString();
        r.ReportedAt = c.ReportedAt;
        r.Narrative = c.Narrative;
        r.DocumentIds = [.. c.DocumentIds];
        r.Suggestion = Json.Write(c.Suggestion);
        r.TriageOutcome = c.Triage?.Outcome.ToString();
        r.Triage = Json.Write(c.Triage);
        r.Final = Json.Write(c.Final);
        r.ProcessingAttempts = c.ProcessingAttempts;
        r.LeaseUntil = c.LeaseUntil;
        r.LastError = c.LastError;
        r.DecidedBy = c.DecidedBy;
        r.DecidedAt = c.DecidedAt;
        r.DecisionNote = c.DecisionNote;
    }

    internal static Claim ToDomain(ClaimRow r) => Claim.Restore(new ClaimSnapshot(
        r.Id, ClaimNumber.Parse(r.ClaimNumber), r.PolicyId, r.ReportedAt, r.Narrative, r.DocumentIds,
        Enum.Parse<ClaimStatus>(r.Status), Json.Read<ClaimSuggestion>(r.Suggestion), Json.Read<TriageResult>(r.Triage),
        Json.Read<FinalClaimFields>(r.Final), r.ProcessingAttempts, r.LeaseUntil, r.LastError, r.DecidedBy, r.DecidedAt,
        r.DecisionNote, r.Version));
}
