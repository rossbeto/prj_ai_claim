using System.Text;
using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Ports;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ClaimsAssist.Infrastructure.Text;

/// <summary>PDF text via PdfPig (no OCR: scanned PDFs give empty text); text/plain must be valid UTF-8.</summary>
internal sealed class PdfPigTextExtractor : ITextExtractor
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public ExtractedText Extract(string fileName, string contentType, ReadOnlyMemory<byte> content) => contentType switch
    {
        "application/pdf" => FromPdf(fileName, content),
        "text/plain" => FromText(fileName, content),
        _ => throw new UnreadableDocumentException(fileName, $"unsupported content type {contentType}"),
    };

    private static ExtractedText FromPdf(string fileName, ReadOnlyMemory<byte> content)
    {
        try
        {
            using var pdf = PdfDocument.Open(content.ToArray());
            var pages = pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p).Trim());
            var text = string.Join("\n\n", pages.Where(p => p.Length > 0));
            return new ExtractedText(text, pdf.NumberOfPages);
        }
#pragma warning disable CA1031 // any parser failure means "unreadable" to the caller
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            throw new UnreadableDocumentException(fileName, "not a readable PDF");
        }
    }

    private static ExtractedText FromText(string fileName, ReadOnlyMemory<byte> content)
    {
        try
        {
            var text = StrictUtf8.GetString(content.Span).TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal);
            return new ExtractedText(text, 1);
        }
        catch (DecoderFallbackException)
        {
            throw new UnreadableDocumentException(fileName, "text files must be UTF-8");
        }
    }
}
