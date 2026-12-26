using ClaimsAssist.Application.Claims;
using ClaimsAssist.Domain.Claims;

namespace ClaimsAssist.Application.Ports;

public interface IClaimRepository
{
    /// <summary>The next value of the claim number sequence.</summary>
    Task<long> NextSequenceAsync(CancellationToken ct);

    /// <summary>Inserts the claim and its pending events in one transaction.</summary>
    Task AddAsync(Claim claim, CancellationToken ct);

    Task<Claim?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Leases the oldest <c>Submitted</c> claim (or a <c>Processing</c> one whose lease expired) for this worker:
    /// <c>FOR UPDATE SKIP LOCKED</c>, then <see cref="Claim.StartProcessing"/> and save, in one transaction.
    /// Null when the queue is empty.
    /// </summary>
    Task<Claim?> TryLeaseNextAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct);

    /// <summary>Updates the claim and appends its pending events, if nobody changed it since it was read
    /// (its <see cref="Claim.Version"/>); otherwise throws <c>ConcurrencyConflictException</c>.</summary>
    Task SaveAsync(Claim claim, CancellationToken ct);

    Task<PagedResult<ClaimSummaryDto>> ListAsync(ClaimQuery query, CancellationToken ct);

    Task<IReadOnlyList<ClaimEvent>> EventsAsync(Guid claimId, CancellationToken ct);
}
