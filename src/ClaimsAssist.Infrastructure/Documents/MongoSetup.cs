using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace ClaimsAssist.Infrastructure.Documents;

internal static class MongoSetup
{
    private static int _registered;

    /// <summary>Process-wide BSON settings: standard GUIDs and camelCase fields. Safe to call more than once.</summary>
    public static void RegisterConventions()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1)
        {
            return;
        }
        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
        ConventionRegistry.Register("claims-assist",
            new ConventionPack { new CamelCaseElementNameConvention(), new IgnoreExtraElementsConvention(true) },
            t => t.Namespace?.StartsWith("ClaimsAssist", StringComparison.Ordinal) == true);
    }

    internal const string RunTtlIndex = "startedAt_ttl";

    public static async Task EnsureIndexesAsync(IMongoDatabase database, int runRetentionDays, CancellationToken ct)
    {
        var documents = database.GetCollection<DocumentRecord>(MongoDocumentStore.CollectionName);
        await documents.Indexes.CreateOneAsync(
            new CreateIndexModel<DocumentRecord>(Builders<DocumentRecord>.IndexKeys.Ascending(d => d.ClaimId).Ascending(d => d.UploadedAt)),
            cancellationToken: ct);

        var runs = database.GetCollection<AiRunDocument>(MongoAiRunLog.CollectionName);
        await runs.Indexes.CreateOneAsync(
            new CreateIndexModel<AiRunDocument>(Builders<AiRunDocument>.IndexKeys.Ascending(r => r.ClaimId).Ascending(r => r.StartedAt)),
            cancellationToken: ct);
        var ttl = TimeSpan.FromDays(runRetentionDays);
        var existing = (await (await runs.Indexes.ListAsync(ct)).ToListAsync(ct))
            .FirstOrDefault(i => i["name"].AsString == RunTtlIndex);
        if (existing is null)
        {
            await runs.Indexes.CreateOneAsync(new CreateIndexModel<AiRunDocument>(
                Builders<AiRunDocument>.IndexKeys.Ascending(r => r.StartedAt),
                new CreateIndexOptions { Name = RunTtlIndex, ExpireAfter = ttl }), cancellationToken: ct);
        }
        else if (existing.GetValue("expireAfterSeconds", BsonNull.Value).ToDouble() != ttl.TotalSeconds)
        {
            // The retention setting changed: update the TTL in place (collMod) instead of rebuilding the index.
            await database.RunCommandAsync<BsonDocument>(new BsonDocument
            {
                ["collMod"] = MongoAiRunLog.CollectionName,
                ["index"] = new BsonDocument { ["name"] = RunTtlIndex, ["expireAfterSeconds"] = (long)ttl.TotalSeconds },
            }, cancellationToken: ct);
        }
    }
}
