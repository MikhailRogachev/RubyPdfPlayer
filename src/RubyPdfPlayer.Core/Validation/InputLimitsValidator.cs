using System.Globalization;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Validation;

/// <summary>Checks PDF files and recognized text against <see cref="InputLimits"/>.</summary>
public static class InputLimitsValidator
{
    /// <summary>
    /// Checks a PDF page count. Call this before the PDF is uploaded to the LLM.
    /// </summary>
    public static LimitCheckResult CheckPageCount(int pageCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageCount);

        var violation = pageCount > InputLimits.MaxPages
            ? LimitViolation.TooManyPages
            : LimitViolation.None;

        return new LimitCheckResult(violation, pageCount, InputLimits.MaxPages);
    }

    /// <summary>
    /// Reads the page count of the PDF at <paramref name="pdfPath"/> and checks it.
    /// Call this before the PDF is uploaded to the LLM.
    /// </summary>
    public static LimitCheckResult CheckPdf(string pdfPath, IPdfInspector pdfInspector)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);
        ArgumentNullException.ThrowIfNull(pdfInspector);

        return CheckPageCount(pdfInspector.GetPageCount(pdfPath));
    }

    /// <summary>
    /// Checks the text recognized by the LLM. A text over the limit is rejected, never truncated.
    /// Characters are counted as user-perceived characters (text elements), so a letter with a
    /// combining accent counts once.
    /// </summary>
    public static LimitCheckResult CheckText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var length = new StringInfo(text).LengthInTextElements;
        var violation = length > InputLimits.MaxCharacters
            ? LimitViolation.TooManyCharacters
            : LimitViolation.None;

        return new LimitCheckResult(violation, length, InputLimits.MaxCharacters);
    }
}
