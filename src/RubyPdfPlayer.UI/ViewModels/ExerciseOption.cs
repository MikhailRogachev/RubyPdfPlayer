using System.Globalization;
using System.IO;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A saved exercise in the list.</summary>
public sealed record ExerciseOption(ExerciseInfo Info)
{
    /// <summary>The name the user gave it, or the name of the PDF.</summary>
    public string Name => string.IsNullOrWhiteSpace(Info.Title) ? PdfName : Info.Title;

    public string PdfName => Path.GetFileNameWithoutExtension(Info.SourcePdf);

    /// <summary>For example "German · 17.12.2026".</summary>
    public string Details =>
        $"{Info.Language.ToDisplayName()} · {Info.CreatedAt.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)}";

    /// <summary>Whether it is the same text, maybe with another name.</summary>
    public bool HasSameText(ExerciseOption other) => Info with { Title = null } == other.Info with { Title = null };
}
