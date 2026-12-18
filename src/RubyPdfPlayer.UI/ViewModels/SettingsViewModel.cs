using System.IO;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.UI.Services;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>The settings window: appearance, default model, API keys and the Gemini model ID. Nothing changes before <b>Save</b>.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;
    private readonly AppSettings _current;
    private readonly AppSettings _edited;
    private readonly IThemeService _themeService;
    private readonly ILogger<SettingsViewModel> _logger;

    /// <summary>Starts with the file as it is now, so changes the user made by hand are not lost.</summary>
    /// <param name="current">The settings all services use. They change when the user saves.</param>
    /// <exception cref="SettingsException">The settings file can't be read.</exception>
    public SettingsViewModel(
        ISettingsStore store, AppSettings current, ILlmKeyChecker llmChecker, ISpeechKeyChecker speechChecker,
        IThemeService themeService, ILogger<SettingsViewModel> logger)
    {
        _store = store;
        _current = current;
        _themeService = themeService;
        _logger = logger;
        _edited = store.Load();

        Theme = Themes.FirstOrDefault(option => option.Theme == _edited.Theme) ?? Themes[0];
        Models = [.. _edited.Models.Select(model => new ModelSettings(model))];
        DefaultModel = Models.FirstOrDefault(model => model.Original.Id == _edited.DefaultModel);
        Providers =
        [
            .. Models
                .GroupBy(model => model.Original.Provider)
                .Select(group => new ProviderSettings(
                    group.Key, [.. group], _edited.Credentials.GetValueOrDefault(group.Key)?.ApiKey ?? string.Empty, llmChecker)),
        ];
        SpeechKey = new KeyField(_edited.Speech.ApiKey, speechChecker.CheckAsync);
    }

    /// <summary>The settings are saved: the window can close.</summary>
    public event Action? Saved;

    public IReadOnlyList<ThemeOption> Themes => ThemeOption.All;

    /// <summary>The windows change when the user saves.</summary>
    [ObservableProperty]
    public partial ThemeOption Theme { get; set; }

    public IReadOnlyList<ModelSettings> Models { get; }

    [ObservableProperty]
    public partial ModelSettings? DefaultModel { get; set; }

    public IReadOnlyList<ProviderSettings> Providers { get; }

    public KeyField SpeechKey { get; }

    /// <summary>Why the settings can't be saved.</summary>
    [ObservableProperty]
    public partial string Error { get; private set; } = string.Empty;

    [RelayCommand]
    private void Save()
    {
        var settings = new AppSettings
        {
            DefaultModel = DefaultModel?.Id.Trim() ?? _edited.DefaultModel,
            Models = [.. Models.Select(model => model.Original with { Id = model.Id.Trim() })],

            Theme = Theme.Theme,

            // Also a provider without a model keeps its key.
            Credentials = new Dictionary<LlmProvider, ProviderCredentials>(_edited.Credentials),
            Speech = new ProviderCredentials { ApiKey = SpeechKey.Key },
        };
        foreach (var provider in Providers)
        {
            settings.Credentials[provider.Provider] = new ProviderCredentials { ApiKey = provider.Key.Key };
        }

        try
        {
            _store.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            _logger.LogError(ex, "The settings can't be saved");
            Error = $"The settings can't be saved: {ex.Message}";
            return;
        }

        _current.CopyFrom(settings);
        _themeService.Apply(settings.Theme);
        Saved?.Invoke();
    }
}

/// <summary>The key of one provider and its models.</summary>
public sealed class ProviderSettings
{
    public ProviderSettings(LlmProvider provider, IReadOnlyList<ModelSettings> models, string savedKey, ILlmKeyChecker checker)
    {
        Provider = provider;
        Models = models;
        Key = new KeyField(savedKey, (key, cancellationToken) =>
            checker.CheckAsync(models[0].Original with { Id = models[0].Id.Trim() }, key, cancellationToken));
        foreach (var model in models)
        {
            model.PropertyChanged += (_, _) => Key.ClearResult();
        }
    }

    public LlmProvider Provider { get; }

    public string Title => string.Join(", ", Models.Select(model => model.Name));

    public KeyField Key { get; }

    public IReadOnlyList<ModelSettings> Models { get; }

    /// <summary>Only the Gemini ID can be changed here: the ID of Claude never has to be entered by the user.</summary>
    public IReadOnlyList<ModelSettings> ModelsWithId => Provider == LlmProvider.Google ? Models : [];
}

/// <summary>One model in the settings window.</summary>
public sealed partial class ModelSettings(LlmModel original) : ObservableObject
{
    public LlmModel Original { get; } = original;

    public string Name => Original.DisplayName;

    [ObservableProperty]
    public partial string Id { get; set; } = original.Id;
}
