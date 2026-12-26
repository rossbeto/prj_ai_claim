using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Policies;
using ClaimsAssist.Application.Ports;

namespace ClaimsAssist.Application.Claims;

public sealed class ListClaims(IClaimRepository claims)
{
    public Task<PagedResult<ClaimSummaryDto>> HandleAsync(ClaimQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return claims.ListAsync(query.Normalised(), ct);
    }
}

public sealed class GetClaim(IClaimRepository claims, IPolicyRepository policies, IDocumentStore documents, IAiRunLog runs)
{
    public async Task<ClaimDetailDto> HandleAsync(Guid id, CancellationToken ct)
    {
        var claim = await claims.GetAsync(id, ct) ?? throw new NotFoundException("claim", id.ToString());
        var policy = await policies.GetAsync(claim.PolicyId, ct) ?? throw new NotFoundException("policy", claim.PolicyId.ToString());
        var docs = await documents.ListAsync(id, ct);
        var events = await claims.EventsAsync(id, ct);
        var aiRuns = await runs.ListAsync(id, ct);
        return new ClaimDetailDto(
            claim.Id, claim.Number.Value, claim.Status, claim.ReportedAt, claim.Narrative, PolicyDto.From(policy),
            [.. docs.Select(d => new DocumentDto(d.Id, d.FileName, d.ContentType, d.Size, d.Pages, d.Text.Length, d.Text))],
            claim.Suggestion, claim.Triage, claim.Final, claim.ProcessingAttempts, claim.LastError,
            claim.DecidedBy, claim.DecidedAt, claim.DecisionNote,
            [.. events.Select(e => new ClaimEventDto(e.At, e.Actor, e.Type, e.Data))],
            [.. aiRuns.Select(r => new AiRunSummaryDto(r.Attempt, r.Call, r.Provider, r.Model, r.PromptVersion, r.StartedAt, r.DurationMs,
                r.Outcome, r.ValidationErrors, r.EvidenceMisses, r.InputTokens, r.OutputTokens))],
            claim.Version);
    }
}

public sealed class GetDocument(IDocumentStore documents)
{
    public async Task<DocumentContent> HandleAsync(Guid claimId, string documentId, CancellationToken ct) =>
        await documents.OpenAsync(claimId, documentId, ct) ?? throw new NotFoundException("document", documentId);
}
