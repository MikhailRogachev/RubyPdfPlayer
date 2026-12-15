namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Reads the number of pages in a PDF file.</summary>
public interface IPdfPageCounter
{
    /// <summary>Returns the number of pages in the PDF file at <paramref name="pdfPath"/>.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a readable PDF.</exception>
    int GetPageCount(string pdfPath);
}
