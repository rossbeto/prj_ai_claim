using System.Security.Cryptography;
using ClaimsAssist.Application.Ports;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;

namespace ClaimsAssist.Infrastructure.Documents;

/// <summary>Documents in MongoDB: bytes in GridFS (bucket "files"), metadata and extracted text in "documents".</summary>
internal sealed class MongoDocumentStore(IMongoDatabase database) : IDocumentStore
{
    internal const string CollectionName = "documents";
    internal const string BucketName = "files";

    private readonly IMongoCollection<DocumentRecord> _documents = database.GetCollection<DocumentRecord>(CollectionName);
    private readonly GridFSBucket _bucket = new(database, new GridFSBucketOptions { BucketName = BucketName });

    public async Task<StoredDocument> SaveAsync(NewDocument document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        var bytes = document.Content.ToArray();
        var fileId = await _bucket.UploadFromBytesAsync(document.FileName, bytes,
            new GridFSUploadOptions { Metadata = new BsonDocument("claimId", document.ClaimId.ToString()) }, ct);
        var record = new DocumentRecord
        {
            Id = ObjectId.GenerateNewId(),
            ClaimId = document.ClaimId,
            FileId = fileId,
            FileName = document.FileName,
            ContentType = document.ContentType,
            Size = bytes.LongLength,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            Text = document.Text,
            Pages = document.Pages,
            UploadedAt = document.UploadedAt.UtcDateTime,
        };
        await _documents.InsertOneAsync(record, cancellationToken: ct);
        return ToStored(record);
    }

    public async Task<IReadOnlyList<StoredDocument>> ListAsync(Guid claimId, CancellationToken ct)
    {
        var records = await _documents.Find(d => d.ClaimId == claimId).SortBy(d => d.UploadedAt).ThenBy(d => d.Id).ToListAsync(ct);
        return [.. records.Select(ToStored)];
    }

    public async Task<DocumentContent?> OpenAsync(Guid claimId, string documentId, CancellationToken ct)
    {
        if (!ObjectId.TryParse(documentId, out var id))
        {
            return null;
        }
        var record = await _documents.Find(d => d.Id == id && d.ClaimId == claimId).SingleOrDefaultAsync(ct);
        if (record is null)
        {
            return null;
        }
        var bytes = await _bucket.DownloadAsBytesAsync(record.FileId, cancellationToken: ct);
        return new DocumentContent(ToStored(record), bytes);
    }

    private static StoredDocument ToStored(DocumentRecord r) =>
        new(r.Id.ToString(), r.ClaimId, r.FileName, r.ContentType, r.Size, r.Sha256, r.Text, r.Pages,
            new DateTimeOffset(DateTime.SpecifyKind(r.UploadedAt, DateTimeKind.Utc)));
}

internal sealed class DocumentRecord
{
    [BsonId] public ObjectId Id { get; set; }
    public Guid ClaimId { get; set; }
    public ObjectId FileId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
    public string Text { get; set; } = "";
    public int Pages { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)] public DateTime UploadedAt { get; set; }
}
