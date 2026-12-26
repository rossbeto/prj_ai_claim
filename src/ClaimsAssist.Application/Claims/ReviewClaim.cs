using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Claims;

/// <summary>Fields the adjuster confirms; a null keeps the AI's value.</summary>
public sealed record ReviewFields(
    DateOnly? IncidentDate = null,
    string? IncidentLocation = null,
    LossType? LossType = null,
    decimal? EstimatedAmount = null,
    string? Currency = null,
    bool? InjuriesReported = null);

public sealed record ReviewClaimCommand(Guid ClaimId, uint ExpectedVersion, ReviewDecision Decision, string Adjuster, string? Note, ReviewFields? Fields);

/// <summary>The adjuster's decision (D-25): only on a triaged claim, only on the version the adjuster saw.</summary>
public sealed class ReviewClaim(IClaimRepository claims, TimeProvider time)
{
    public async Task<Claim> HandleAsync(ReviewClaimCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var claim = await claims.GetAsync(command.ClaimId, ct) ?? throw new NotFoundException("claim", command.ClaimId.ToString());
        if (claim.Version != command.ExpectedVersion)
        {
            throw new ConcurrencyConflictException($"claim {claim.Number} changed since you loaded it; reload and review again");
        }
        var s = claim.Suggestion;
        var f = command.Fields ?? new ReviewFields();
        var final = new FinalClaimFields(
            f.IncidentDate ?? s?.IncidentDate,
            f.IncidentLocation ?? s?.IncidentLocation,
            f.LossType ?? s?.LossType,
            f.EstimatedAmount ?? s?.EstimatedAmount,
            f.Currency ?? s?.Currency,
            f.InjuriesReported ?? s?.InjuriesReported);
        claim.Decide(command.Decision, command.Adjuster?.Trim() ?? string.Empty, final, command.Note, time.GetUtcNow());
        await claims.SaveAsync(claim, ct);
        return claim;
    }
}

/// <summary>Run the AI again: after a failure, or when the adjuster wants a fresh reading.</summary>
public sealed class ReprocessClaim(IClaimRepository claims, IWorkSignal signal, TimeProvider time)
{
    public async Task<Claim> HandleAsync(Guid claimId, string? actor, CancellationToken ct)
    {
        var claim = await claims.GetAsync(claimId, ct) ?? throw new NotFoundException("claim", claimId.ToString());
        claim.RequestReprocess(string.IsNullOrWhiteSpace(actor) ? "adjuster" : actor.Trim(), time.GetUtcNow());
        await claims.SaveAsync(claim, ct);
        signal.Notify();
        return claim;
    }
}
