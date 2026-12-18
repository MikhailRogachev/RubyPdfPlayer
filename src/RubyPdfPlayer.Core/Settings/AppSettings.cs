using System.Text.Json.Serialization;

namespace RubyPdfPlayer.Core.Settings;

/// <summary>
/// Everything stored in <c>%USERPROFILE%\.rubypdfplayer\settings.json</c>:
/// the models the user can choose, the credentials for each provider and for the speech service.
/// </summary>
public sealed class AppSettings
{
    /// <summary>The <see cref="LlmModel.Id"/> selected when the application starts.</summary>
    public string DefaultModel { get; set; } = string.Empty;

    public List<LlmModel> Models { get; set; } = [];

    /// <summary>Light or dark windows. A file without it follows Windows.</summary>
    public AppTheme Theme { get; set; } = AppTheme.System;

    public Dictionary<LlmProvider, ProviderCredentials> Credentials { get; set; } = [];

    /// <summary>The Google Cloud Text-to-Speech key. Separate from the Gemini key in <see cref="Credentials"/>.</summary>
    public ProviderCredentials Speech { get; set; } = new();

    /// <summary>
    /// Whether the file has encrypted keys that can't be read, e.g. because it comes from another PC.
    /// These keys are empty here, so the user has to enter them again.
    /// </summary>
    [JsonIgnore]
    public bool HasUnreadableKeys { get; internal set; }

    /// <summary>The settings written on first run. The user adds the API keys.</summary>
    public static AppSettings CreateDefault() => new()
    {
        DefaultModel = "claude-opus-5-5",
        Models =
        [
            new LlmModel("claude-opus-5-5", "Claude Opus 5.5", LlmProvider.Anthropic),
            new LlmModel("gemini-4-hydrogen", "Gemini 4 Hydrogen", LlmProvider.Google),
        ],
        Credentials = new()
        {
            [LlmProvider.Anthropic] = new ProviderCredentials(),
            [LlmProvider.Google] = new ProviderCredentials(),
        },
    };

    /// <summary>
    /// A model can be used when it has an ID and its provider has an API key.
    /// The UI shows the other models as unavailable.
    /// </summary>
    public bool IsAvailable(LlmModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        return !string.IsNullOrWhiteSpace(model.Id)
            && Credentials.TryGetValue(model.Provider, out var credentials)
            && credentials is not null
            && credentials.HasApiKey;
    }

    [JsonIgnore]
    public IEnumerable<LlmModel> AvailableModels => Models.Where(IsAvailable);

    /// <summary>
    /// Takes over all values after the user changed the settings. Every service has this one instance,
    /// so the changes work without a restart.
    /// </summary>
    public void CopyFrom(AppSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        DefaultModel = other.DefaultModel;
        Models = other.Models;
        Theme = other.Theme;
        Credentials = other.Credentials;
        Speech = other.Speech;
        HasUnreadableKeys = other.HasUnreadableKeys;
    }

    /// <summary>Replaces missing (<c>null</c>) sections read from a hand-edited file with empty ones.</summary>
    internal void Normalize()
    {
        DefaultModel ??= string.Empty;
        Models ??= [];
        Models.RemoveAll(m => m is null);
        Credentials ??= [];
        Speech ??= new ProviderCredentials();
    }
}
