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
    /// Checks the PDF at <paramref name="pdfPath"/>: first its page count, then the characters of the whole document.
    /// Call this before the PDF is uploaded to the LLM.
    /// </summary>
    public static LimitCheckResult CheckPdf(string pdfPath, IPdfInspector pdfInspector)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);
        ArgumentNullException.ThrowIfNull(pdfInspector);

        var pages = CheckPageCount(pdfInspector.GetPageCount(pdfPath));
        return pages.IsValid
            ? CheckCharacterCount(pdfInspector.GetCharacterCount(pdfPath))
            : pages;
    }

    /// <summary>
    /// Checks the text recognized by the LLM. It catches scanned PDFs, whose characters can't be counted before.
    /// A text over the limit is rejected, never truncated.
    /// Characters are counted as user-perceived characters (text elements), so a letter with a
    /// combining accent counts once.
    /// </summary>
    public static LimitCheckResult CheckText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return CheckCharacterCount(CountCharacters(text));
    }

    /// <summary>Checks a number of characters, counted with <see cref="CountCharacters"/>.</summary>
    public static LimitCheckResult CheckCharacterCount(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var violation = count > InputLimits.MaxCharacters
            ? LimitViolation.TooManyCharacters
            : LimitViolation.None;

        return new LimitCheckResult(violation, count, InputLimits.MaxCharacters);
    }

    /// <summary>The number of user-perceived characters (text elements).</summary>
    public static int CountCharacters(string text) => new StringInfo(text).LengthInTextElements;
}
