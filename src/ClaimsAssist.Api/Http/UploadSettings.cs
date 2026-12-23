using System.ComponentModel.DataAnnotations;

namespace ClaimsAssist.Api.Http;

public sealed class UploadSettings
{
    [Range(1, 20)] public int MaxFiles { get; set; } = 5;

    [Range(1, 100 * 1024 * 1024)] public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>The whole multipart body: every file at its limit plus 1 MB for the text fields.</summary>
    public long MaxRequestBytes => (MaxFiles * MaxFileBytes) + (1024 * 1024);
}
