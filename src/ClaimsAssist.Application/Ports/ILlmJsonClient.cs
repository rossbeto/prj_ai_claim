using System.Text.Json.Nodes;

namespace ClaimsAssist.Application.Ports;

/// <summary>A model that answers with one JSON document constrained by a schema (D-21). Adapters live in Infrastructure.</summary>
public interface ILlmJsonClient
{
    /// <summary>"ollama", "openai" or "fake".</summary>
    string Provider { get; }

    string Model { get; }

    /// <summary>True when the model runs on this machine or network; prompts to non-local models are redacted.</summary>
    bool IsLocal { get; }

    /// <summary>A cheap "is the model there?" check (no generation), used while backing off after an outage.</summary>
    Task<bool> IsReachableAsync(CancellationToken ct);

    /// <exception cref="LlmUnavailableException">the model can't be reached (try again later).</exception>
    Task<LlmRawResult> CompleteJsonAsync(LlmRequest request, CancellationToken ct);
}

public enum LlmRole { User, Assistant }

public sealed record LlmMessage(LlmRole Role, string Content);

public sealed record LlmRequest(string System, IReadOnlyList<LlmMessage> Messages, JsonNode Schema, string Purpose)
{
    /// <summary>The same conversation plus the model's rejected answer and what was wrong with it.</summary>
    public LlmRequest WithRetry(string previousAnswer, string correction) =>
        this with { Messages = [.. Messages, new LlmMessage(LlmRole.Assistant, previousAnswer), new LlmMessage(LlmRole.User, correction)] };
}

/// <param name="Truncated">the output hit the token limit, so the JSON is probably cut off.</param>
public sealed record LlmRawResult(string Text, string Model, int InputTokens, int OutputTokens, TimeSpan Duration, bool Truncated = false);

/// <summary>The model is down, unreachable or timed out: not the claim's fault, retry later.</summary>
public sealed class LlmUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
