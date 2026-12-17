using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A language in the language list.</summary>
public sealed record LanguageOption(ExerciseLanguage Language)
{
    public string Name => Language.ToDisplayName();
}
