namespace ClaimsAssist.Application.Ports;

/// <summary>Uploaded documents: the bytes plus the extracted text (MongoDB GridFS in production).</summary>
public interface IDocumentStore
{
    Task<StoredDocument> SaveAsync(NewDocument document, CancellationToken ct);

    Task<IReadOnlyList<StoredDocument>> ListAsync(Guid claimId, CancellationToken ct);

    /// <summary>The document and its bytes, or null when the id is unknown or belongs to another claim.</summary>
    Task<DocumentContent?> OpenAsync(Guid claimId, string documentId, CancellationToken ct);
}

public sealed record NewDocument(
    Guid ClaimId, string FileName, string ContentType, ReadOnlyMemory<byte> Content, string Text, int Pages, DateTimeOffset UploadedAt);

public sealed record StoredDocument(
    string Id, Guid ClaimId, string FileName, string ContentType, long Size, string Sha256, string Text, int Pages, DateTimeOffset UploadedAt);

public sealed record DocumentContent(StoredDocument Meta, byte[] Content);
