using ClaimsAssist.Application.Claims;

namespace ClaimsAssist.Api.Http;

/// <summary>Type is decided by the extension and confirmed by the content (PDF magic bytes); the browser's header is ignored.</summary>
public static class UploadValidator
{
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    public static async Task<UploadedFile> ReadAsync(IFormFile file, UploadSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(settings);
        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new UploadRejectedException(StatusCodes.Status400BadRequest, "every file needs a name");
        }
        if (file.Length > settings.MaxFileBytes)
        {
            throw new UploadRejectedException(StatusCodes.Status413PayloadTooLarge,
                $"{name} is {file.Length} bytes; the limit is {settings.MaxFileBytes}");
        }
        if (file.Length == 0)
        {
            throw new UploadRejectedException(StatusCodes.Status400BadRequest, $"{name} is empty");
        }
        var contentType = Path.GetExtension(name).ToUpperInvariant() switch
        {
            ".PDF" => "application/pdf",
            ".TXT" => "text/plain",
            _ => throw new UploadRejectedException(StatusCodes.Status415UnsupportedMediaType,
                $"{name}: only .pdf and .txt documents are accepted"),
        };
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        if (contentType == "application/pdf" && !bytes.AsSpan().StartsWith(PdfMagic))
        {
            throw new UploadRejectedException(StatusCodes.Status415UnsupportedMediaType, $"{name} is not a PDF");
        }
        return new UploadedFile(name, contentType, bytes);
    }
}
