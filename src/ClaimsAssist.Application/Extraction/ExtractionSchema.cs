using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Extraction;

/// <summary>What the model must return. Strings for dates and enums, so that bad values become validation errors, not parse failures.</summary>
public sealed record ExtractionDto(
    string? IncidentDate,
    string? IncidentLocation,
    string LossType,
    decimal? EstimatedAmount,
    string? Currency,
    string Summary,
    bool InjuriesReported,
    IReadOnlyList<string> PartiesInvolved,
    string? VehicleRegistration,
    string? PoliceReportNumber,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> FraudIndicators,
    IReadOnlyList<EvidenceDto> Evidence,
    double Confidence);

public sealed record EvidenceDto(string Field, string Quote);

public static class ExtractionSchema
{
    public const string Version = "claims-extraction.v1";

    /// <summary>Lenient reading of the model's answer (camelCase, case-insensitive).</summary>
    public static readonly JsonSerializerOptions ReadOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>The JSON schema sent to the model: every property required, no extra properties, enum for lossType.</summary>
    public static JsonNode Json() => Cached.Value.DeepClone();

    private static readonly Lazy<JsonNode> Cached = new(Build);

    private static JsonNode Build()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            RespectNullableAnnotations = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        var schema = options.GetJsonSchemaAsNode(typeof(ExtractionDto), new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true });
        Close(schema);
        var props = schema["properties"]!.AsObject();
        props["lossType"] = new JsonObject
        {
            ["type"] = "string",
            ["enum"] = new JsonArray([.. Enum.GetNames<LossType>().Select(n => (JsonNode)n)]),
        };
        props["confidence"]!["minimum"] = 0;
        props["confidence"]!["maximum"] = 1;
        props["incidentDate"]!["description"] = "yyyy-MM-dd, or null if not stated";
        props["currency"]!["description"] = "ISO 4217 code, e.g. MYR";
        props["summary"]!["maxLength"] = 400;
        props["evidence"]!["maxItems"] = 15;
        return schema;
    }

    /// <summary>Strict-mode friendly: all properties required, additionalProperties false, recursively.</summary>
    private static void Close(JsonNode? node)
    {
        if (node is not JsonObject obj)
        {
            return;
        }
        if (obj["properties"] is JsonObject props)
        {
            obj["required"] = new JsonArray([.. props.Select(p => (JsonNode)p.Key)]);
            obj["additionalProperties"] = false;
            foreach (var p in props)
            {
                Close(p.Value);
            }
        }
        Close(obj["items"]);
    }
}
