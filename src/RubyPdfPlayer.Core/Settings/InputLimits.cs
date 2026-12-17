namespace RubyPdfPlayer.Core.Settings;

/// <summary>
/// Limits on the PDF files the application accepts.
/// This is the only place these values are defined.
/// </summary>
public static class InputLimits
{
    /// <summary>The maximum number of pages in a PDF file.</summary>
    public const int MaxPages = 3;

    /// <summary>The maximum number of characters in the whole document, in all its languages together.</summary>
    public const int MaxCharacters = 10_000;
}
