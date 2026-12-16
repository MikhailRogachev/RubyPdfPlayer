using RubyPdfPlayer.Core.Validation;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Inspects a PDF file before it is uploaded: is it accepted, and how many pages does it have.</summary>
public interface IPdfInspector
{
    /// <summary>Returns the number of pages in the PDF file at <paramref name="pdfPath"/>.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a readable PDF.</exception>
    /// <exception cref="UnsupportedPdfException">The PDF is password-protected or has form elements.</exception>
    int GetPageCount(string pdfPath);
}
