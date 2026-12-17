using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Validation;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Tokens;

namespace RubyPdfPlayer.LLM.Client.Pdf;

/// <summary>
/// Inspects a PDF file with PdfPig, without calling the LLM, and counts its pages and characters.
/// Rejects password-protected PDFs and PDFs with form elements.
/// </summary>
public sealed class PdfInspector : IPdfInspector
{
    public int GetPageCount(string pdfPath) => Read(pdfPath, document => document.NumberOfPages);

    public int GetCharacterCount(string pdfPath) =>
        Read(pdfPath, document => document.GetPages().Sum(page => InputLimitsValidator.CountCharacters(page.Text)));

    private static int Read(string pdfPath, Func<PdfDocument, int> read)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);

        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("The PDF file was not found.", pdfPath);
        }

        try
        {
            using var document = PdfDocument.Open(pdfPath);

            // Also true for a PDF that opens without a password but restricts printing or copying.
            if (document.IsEncrypted)
            {
                throw new UnsupportedPdfException(UnsupportedPdfReason.PasswordProtected, pdfPath);
            }

            if (HasFormElements(document))
            {
                throw new UnsupportedPdfException(UnsupportedPdfReason.HasFormElements, pdfPath);
            }

            return read(document);
        }
        catch (PdfDocumentEncryptedException ex)
        {
            throw new UnsupportedPdfException(UnsupportedPdfReason.PasswordProtected, pdfPath, ex);
        }
        catch (Exception ex) when (ex is not (UnsupportedPdfException or IOException or UnauthorizedAccessException))
        {
            // PdfPig throws many exception types for damaged files, not only PdfDocumentFormatException.
            throw new InvalidDataException($"The file is not a readable PDF: {pdfPath}", ex);
        }
    }

    /// <summary>
    /// Looks at the form dictionary itself instead of <see cref="PdfDocument.TryGetForm"/>, which parses every
    /// field and throws on a damaged one. Some tools leave an empty form behind: that is not a form element.
    /// </summary>
    private static bool HasFormElements(PdfDocument document)
    {
        if (!document.Structure.Catalog.CatalogDictionary.TryGet(NameToken.AcroForm, out var formToken)
            || Resolve(document, formToken) is not DictionaryToken form)
        {
            return false;
        }

        return form.ContainsKey(NameToken.Xfa)
            || (form.TryGet(NameToken.Fields, out var fieldsToken)
                && Resolve(document, fieldsToken) is ArrayToken { Length: > 0 });
    }

    private static IToken? Resolve(PdfDocument document, IToken token) =>
        token is IndirectReferenceToken reference
            ? document.Structure.GetObject(reference.Data)?.Data
            : token;
}
