namespace ClaimsAssist.Domain.Common;

/// <summary>A business rule was violated by the input (mapped to 422 by the API).</summary>
public class DomainValidationException(string message) : Exception(message);

/// <summary>An action is not allowed in the claim's current status (mapped to 409).</summary>
public sealed class InvalidTransitionException(string from, string action)
    : Exception($"cannot {action} a claim in status {from}")
{
    public string From { get; } = from;

    public string Action { get; } = action;
}
