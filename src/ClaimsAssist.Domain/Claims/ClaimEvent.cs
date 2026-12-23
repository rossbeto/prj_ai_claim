namespace ClaimsAssist.Domain.Claims;

/// <summary>One append-only audit entry on the claim timeline.</summary>
public sealed record ClaimEvent(DateTimeOffset At, string Actor, string Type, IReadOnlyDictionary<string, string?> Data);

public static class ClaimEventTypes
{
    public const string Submitted = "submitted";
    public const string ProcessingStarted = "processing_started";
    public const string AiExtracted = "ai_extracted";
    public const string AiFailed = "ai_failed";
    public const string Triaged = "triaged";
    public const string FieldEdited = "field_edited";
    public const string Decided = "decided";
    public const string ReprocessRequested = "reprocess_requested";
}

public static class Actors
{
    public const string System = "system";
    public const string Ai = "ai";
}
