namespace RubyPdfPlayer.Core.Settings;

/// <summary>An LLM model the user can choose.</summary>
/// <param name="Id">The exact model name the provider's API expects, e.g. <c>claude-opus-5-5</c>.</param>
/// <param name="DisplayName">The name shown in the UI.</param>
/// <param name="Provider">The provider whose API serves the model.</param>
/// <param name="MaxOutputTokens">
/// The most tokens the model may write in one answer, including its thinking. This is a technical limit;
/// the limit on the text itself is <see cref="InputLimits.MaxCharacters"/>.
/// </param>
public sealed record LlmModel(
    string Id, string DisplayName, LlmProvider Provider, int MaxOutputTokens = LlmModel.DefaultMaxOutputTokens)
{
    /// <summary>Used when the settings file has no value for a model.</summary>
    public const int DefaultMaxOutputTokens = 32_000;
}
