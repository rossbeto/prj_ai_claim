namespace ClaimsAssist.Api.Http;

/// <summary>An upload refused before it reaches a use case: 400 (bad form), 413 (too large) or 415 (type).</summary>
public sealed class UploadRejectedException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
