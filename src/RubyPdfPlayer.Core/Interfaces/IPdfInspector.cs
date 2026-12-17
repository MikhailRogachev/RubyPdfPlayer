using RubyPdfPlayer.Core.Validation;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Inspects a PDF file before it is uploaded: is it accepted, and how many pages does it have.</summary>
public interface IPdfInspector
{
    /// <summary>Returns the number of pages in the PDF file at <paramref name="pdfPath"/>.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a readable PDF.</exception>
    /// <exception cref="IOException">The file can't be read, e.g. another program has locked it.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the file.</exception>
    /// <exception cref="UnsupportedPdfException">The PDF is password-protected or has form elements.</exception>
    int GetPageCount(string pdfPath);

    /// <summary>
    /// Returns the number of characters in the whole document, in all languages. Call it after the page limit check,
    /// because it reads every page. A scanned PDF has no text to count: the result is 0.
    /// Throws the same exceptions as <see cref="GetPageCount"/>.
    /// </summary>
    int GetCharacterCount(string pdfPath);
}
