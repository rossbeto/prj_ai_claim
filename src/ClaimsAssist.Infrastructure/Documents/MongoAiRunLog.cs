using ClaimsAssist.Application.Ports;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace ClaimsAssist.Infrastructure.Documents;

/// <summary>Collection <c>ai_runs</c>: one document per model call, redacted by the caller, expired by a TTL index.</summary>
internal sealed class MongoAiRunLog(IMongoDatabase database) : IAiRunLog
{
    internal const string CollectionName = "ai_runs";

    private readonly IMongoCollection<AiRunDocument> _runs = database.GetCollection<AiRunDocument>(CollectionName);

    public Task AddAsync(AiRunRecord run, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(run);
        return _runs.InsertOneAsync(new AiRunDocument
        {
            Id = ObjectId.GenerateNewId(),
            ClaimId = run.ClaimId,
            Attempt = run.Attempt,
            Call = run.Call,
            Provider = run.Provider,
            Model = run.Model,
            PromptVersion = run.PromptVersion,
            SchemaVersion = run.SchemaVersion,
            StartedAt = run.StartedAt.UtcDateTime,
            DurationMs = run.DurationMs,
            Input = new AiRunInput { System = run.InputSystem, User = run.InputUser },
            RawOutput = run.RawOutput,
            ParsedOk = run.ParsedOk,
            ValidationErrors = [.. run.ValidationErrors],
            EvidenceMisses = [.. run.EvidenceMisses],
            InputTokens = run.InputTokens,
            OutputTokens = run.OutputTokens,
            Outcome = run.Outcome,
        }, cancellationToken: ct);
    }

    public async Task<IReadOnlyList<AiRunRecord>> ListAsync(Guid claimId, CancellationToken ct)
    {
        var docs = await _runs.Find(r => r.ClaimId == claimId).SortBy(r => r.StartedAt).ThenBy(r => r.Id).ToListAsync(ct);
        return [.. docs.Select(d => new AiRunRecord(
            d.ClaimId, d.Attempt, d.Call, d.Provider, d.Model, d.PromptVersion, d.SchemaVersion,
            new DateTimeOffset(DateTime.SpecifyKind(d.StartedAt, DateTimeKind.Utc)), d.DurationMs,
            d.Input.System, d.Input.User, d.RawOutput, d.ParsedOk, d.ValidationErrors, d.EvidenceMisses,
            d.InputTokens, d.OutputTokens, d.Outcome))];
    }
}

internal sealed class AiRunDocument
{
    [BsonId] public ObjectId Id { get; set; }
    public Guid ClaimId { get; set; }
    public int Attempt { get; set; }
    public int Call { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string PromptVersion { get; set; } = "";
    public string SchemaVersion { get; set; } = "";
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)] public DateTime StartedAt { get; set; }
    public long DurationMs { get; set; }
    public AiRunInput Input { get; set; } = new();
    public string? RawOutput { get; set; }
    public bool ParsedOk { get; set; }
    public List<string> ValidationErrors { get; set; } = [];
    public List<string> EvidenceMisses { get; set; } = [];
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public string Outcome { get; set; } = "";
}

internal sealed class AiRunInput
{
    public string System { get; set; } = "";
    public string User { get; set; } = "";
}
