using System.Globalization;
using System.IO;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A saved exercise in the list.</summary>
public sealed record ExerciseOption(ExerciseInfo Info)
{
    public string Name => Path.GetFileNameWithoutExtension(Info.SourcePdf);

    /// <summary>For example "German · 17.12.2026".</summary>
    public string Details =>
        $"{Info.Language.ToDisplayName()} · {Info.CreatedAt.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)}";
}
