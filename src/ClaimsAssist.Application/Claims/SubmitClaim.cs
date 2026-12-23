using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Common;

namespace ClaimsAssist.Application.Claims;

public sealed record UploadedFile(string FileName, string ContentType, ReadOnlyMemory<byte> Content);

public sealed record SubmitClaimCommand(string PolicyNumber, string Narrative, IReadOnlyList<UploadedFile> Files);

/// <summary>
/// First notice of loss: documents first (Mongo), then the claim and its <c>submitted</c> event (Postgres),
/// then wake the worker. A failure between the two writes leaves only orphaned documents (D-12).
/// </summary>
public sealed class SubmitClaim(
    IPolicyRepository policies,
    IClaimRepository claims,
    IDocumentStore documents,
    ITextExtractor textExtractor,
    IWorkSignal workSignal,
    TimeProvider time)
{
    public const int MaxFiles = 5;

    public async Task<SubmitClaimResult> HandleAsync(SubmitClaimCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Files.Count > MaxFiles)
        {
            throw new DomainValidationException($"at most {MaxFiles} documents per claim (got {command.Files.Count})");
        }
        var policy = await policies.GetByNumberAsync(command.PolicyNumber.Trim(), ct)
            ?? throw new NotFoundException("policy", command.PolicyNumber);
        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var number = ClaimNumber.Next(now.Year, await claims.NextSequenceAsync(ct));

        // Validate the claim before storing anything (no orphans for an invalid narrative).
        _ = Claim.Submit(id, number, policy, command.Narrative, [], now);

        var texts = command.Files.Select(f => (File: f, Text: textExtractor.Extract(f.FileName, f.ContentType, f.Content))).ToList();
        var stored = new List<string>(texts.Count);
        foreach (var (file, text) in texts)
        {
            var doc = await documents.SaveAsync(
                new NewDocument(id, Path.GetFileName(file.FileName), file.ContentType, file.Content, text.Text, text.Pages, now), ct);
            stored.Add(doc.Id);
        }

        var claim = Claim.Submit(id, number, policy, command.Narrative, stored, now);
        await claims.AddAsync(claim, ct);
        workSignal.Notify();
        return new SubmitClaimResult(claim.Id, claim.Number.Value, claim.Status);
    }
}
