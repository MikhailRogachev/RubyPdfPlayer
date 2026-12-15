using RubyPdfPlayer.Core.Interfaces;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;

namespace RubyPdfPlayer.LLM.Client.Pdf;

/// <summary>Reads the page count of a PDF file with PdfPig, without calling the LLM.</summary>
public sealed class PdfPigPageCounter : IPdfPageCounter
{
    public int GetPageCount(string pdfPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);

        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("The PDF file was not found.", pdfPath);
        }

        try
        {
            using var document = PdfDocument.Open(pdfPath);
            return document.NumberOfPages;
        }
        catch (PdfDocumentFormatException ex)
        {
            throw new InvalidDataException($"The file is not a readable PDF: {pdfPath}", ex);
        }
    }
}
