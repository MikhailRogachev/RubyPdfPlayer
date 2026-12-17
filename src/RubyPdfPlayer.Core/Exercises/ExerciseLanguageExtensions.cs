namespace RubyPdfPlayer.Core.Exercises;

public static class ExerciseLanguageExtensions
{
    /// <summary>The code used in exercise files, file names and the prompt: <c>de</c>, <c>en</c> or <c>ru</c>.</summary>
    public static string ToCode(this ExerciseLanguage language) => language switch
    {
        ExerciseLanguage.De => "de",
        ExerciseLanguage.En => "en",
        ExerciseLanguage.Ru => "ru",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    /// <summary>The English name, for the prompt, messages and the UI.</summary>
    public static string ToDisplayName(this ExerciseLanguage language) => language switch
    {
        ExerciseLanguage.De => "German",
        ExerciseLanguage.En => "English",
        ExerciseLanguage.Ru => "Russian",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };
}
