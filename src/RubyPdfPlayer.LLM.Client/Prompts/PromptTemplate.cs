using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>
/// The contents of <c>prompt.json</c>. Each prompt is a list of lines so the file stays easy to edit.
/// The placeholders <c>{MaxPages}</c> and <c>{MaxCharacters}</c> are filled in from <see cref="InputLimits"/>,
/// <c>{Language}</c> (German) and <c>{LanguageCode}</c> (de) from the language the user chose.
/// </summary>
public sealed class PromptTemplate
{
    private const string LanguagePlaceholder = "{Language}";

    /// <summary>The instructions sent as the system prompt.</summary>
    public List<string> System { get; set; } = [];

    /// <summary>The request sent next to the PDF.</summary>
    public List<string> User { get; set; } = [];

    /// <summary>
    /// Joins the lines and fills in the limits and the language. A prompt edited by the user may not mention the
    /// language: then it is added, so the model always knows which text to return.
    /// </summary>
    public RenderedPrompt Render(ExerciseLanguage language)
    {
        var user = System.Concat(User).Any(line => line.Contains(LanguagePlaceholder, StringComparison.Ordinal))
            ? User
            : [.. User, $"Return only the {LanguagePlaceholder} text and leave out all other languages."];

        return new(Fill(System, language), Fill(user, language));
    }

    private static string Fill(IEnumerable<string> lines, ExerciseLanguage language) => string.Join('\n', lines)
        .Replace(LanguagePlaceholder, language.ToDisplayName(), StringComparison.Ordinal)
        .Replace("{LanguageCode}", language.ToCode(), StringComparison.Ordinal)
        .Replace("{MaxPages}", InputLimits.MaxPages.ToString(), StringComparison.Ordinal)
        .Replace("{MaxCharacters}", InputLimits.MaxCharacters.ToString(), StringComparison.Ordinal);
}

/// <summary>The prompt as sent to the model, with the limits and the language filled in.</summary>
public sealed record RenderedPrompt(string System, string User);
