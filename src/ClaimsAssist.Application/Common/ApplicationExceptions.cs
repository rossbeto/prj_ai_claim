using ClaimsAssist.Domain.Common;

namespace ClaimsAssist.Application.Common;

/// <summary>The requested thing doesn't exist (404).</summary>
public sealed class NotFoundException(string what, string key) : Exception($"{what} '{key}' was not found")
{
    public string What { get; } = what;

    public string Key { get; } = key;
}

/// <summary>Someone else changed the claim since it was read (409/412).</summary>
public sealed class ConcurrencyConflictException(string message) : Exception(message);

/// <summary>An uploaded document can't be read (corrupt PDF, invalid UTF-8) (422).</summary>
public sealed class UnreadableDocumentException(string fileName, string reason)
    : DomainValidationException($"'{fileName}' can't be read: {reason}");
