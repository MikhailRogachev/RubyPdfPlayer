namespace RubyPdfPlayer.Core.Settings;

/// <summary>An LLM model the user can choose.</summary>
/// <param name="Id">The exact model name the provider's API expects, e.g. <c>claude-opus-5-5</c>.</param>
/// <param name="DisplayName">The name shown in the UI.</param>
/// <param name="Provider">The provider whose API serves the model.</param>
public sealed record LlmModel(string Id, string DisplayName, LlmProvider Provider);
