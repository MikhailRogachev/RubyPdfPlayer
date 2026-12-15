using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>
/// The contents of <c>prompt.json</c>. Each prompt is a list of lines so the file stays easy to edit.
/// The placeholders <c>{MaxPages}</c> and <c>{MaxCharacters}</c> are filled in from <see cref="InputLimits"/>.
/// </summary>
public sealed class PromptTemplate
{
    /// <summary>The instructions sent as the system prompt.</summary>
    public List<string> System { get; set; } = [];

    /// <summary>The request sent next to the PDF.</summary>
    public List<string> User { get; set; } = [];

    /// <summary>Joins the lines and fills in the limits.</summary>
    public RenderedPrompt Render() => new(Fill(System), Fill(User));

    private static string Fill(IEnumerable<string> lines) => string.Join('\n', lines)
        .Replace("{MaxPages}", InputLimits.MaxPages.ToString(), StringComparison.Ordinal)
        .Replace("{MaxCharacters}", InputLimits.MaxCharacters.ToString(), StringComparison.Ordinal);
}

/// <summary>The prompt as sent to the model, with the limits filled in.</summary>
public sealed record RenderedPrompt(string System, string User);
