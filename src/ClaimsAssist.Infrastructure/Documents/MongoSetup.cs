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

    public static Task EnsureIndexesAsync(IMongoDatabase database, CancellationToken ct)
    {
        var documents = database.GetCollection<DocumentRecord>(MongoDocumentStore.CollectionName);
        return documents.Indexes.CreateOneAsync(
            new CreateIndexModel<DocumentRecord>(Builders<DocumentRecord>.IndexKeys.Ascending(d => d.ClaimId).Ascending(d => d.UploadedAt)),
            cancellationToken: ct);
    }
}
