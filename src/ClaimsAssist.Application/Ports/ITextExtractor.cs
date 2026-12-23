namespace ClaimsAssist.Application.Ports;

/// <summary>Text out of an uploaded document (PdfPig for PDFs, UTF-8 for text files).</summary>
public interface ITextExtractor
{
    /// <exception cref="Common.UnreadableDocumentException">the content can't be read as that type.</exception>
    ExtractedText Extract(string fileName, string contentType, ReadOnlyMemory<byte> content);
}

public sealed record ExtractedText(string Text, int Pages);
