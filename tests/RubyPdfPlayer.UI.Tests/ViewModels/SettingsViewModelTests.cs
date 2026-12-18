using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.UI.Services;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI.Tests.ViewModels;

[TestFixture]
public class SettingsViewModelTests
{
    private AppSettings _current = null!;
    private FakeStore _store = null!;
    private FakeChecker _checker = null!;
    private FakeThemes _themes = null!;

    [SetUp]
    public void SetUp()
    {
        _current = AppSettings.CreateDefault();
        _store = new FakeStore();
        _store.File.Credentials[LlmProvider.Anthropic].ApiKey = "claude-key";
        _checker = new FakeChecker();
        _themes = new FakeThemes();
    }

    [Test]
    public void Open_HidesSavedKeys()
    {
        var viewModel = CreateViewModel();
        var (claude, gemini) = (viewModel.Providers[0], viewModel.Providers[1]);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.DefaultModel!.Name, Is.EqualTo("Claude Opus 5.5"));
            Assert.That((claude.Title, claude.Key.ShowsDots, claude.Key.NewKey), Is.EqualTo(("Claude Opus 5.5", true, "")));
            Assert.That(claude.ModelsWithId, Is.Empty);
            Assert.That((gemini.Title, gemini.Key.ShowsDots, gemini.Key.CanKeepSavedKey), Is.EqualTo(("Gemini 4 Hydrogen", false, false)));
            Assert.That(gemini.ModelsWithId[0].Id, Is.EqualTo("gemini-4-hydrogen"));
            Assert.That(viewModel.SpeechKey.IsChanging, Is.True);
        });
    }

    [Test]
    public void Save_WritesTheFileAndChangesTheRunningApplication()
    {
        var viewModel = CreateViewModel();
        var saved = 0;
        viewModel.Saved += () => saved++;
        viewModel.Providers[1].Key.NewKey = " gemini-key ";
        viewModel.Providers[1].Models[0].Id = " gemini-5 ";
        viewModel.SpeechKey.NewKey = "speech-key";
        viewModel.DefaultModel = viewModel.Models[1];

        viewModel.SaveCommand.Execute(null);

        foreach (var settings in new[] { _store.File, _current })
        {
            Assert.Multiple(() =>
            {
                Assert.That(settings.DefaultModel, Is.EqualTo("gemini-5"));
                Assert.That(settings.Models[1].Id, Is.EqualTo("gemini-5"));
                Assert.That(settings.Credentials[LlmProvider.Anthropic].ApiKey, Is.EqualTo("claude-key"), "not changed");
                Assert.That(settings.Credentials[LlmProvider.Google].ApiKey, Is.EqualTo("gemini-key"));
                Assert.That(settings.Speech.ApiKey, Is.EqualTo("speech-key"));
            });
        }

        Assert.That(saved, Is.EqualTo(1));
    }

    [Test]
    public void Theme_ChangesOnlyAfterSaving()
    {
        _store.File.Theme = AppTheme.Light;
        var viewModel = CreateViewModel();
        Assert.That(viewModel.Theme.Name, Is.EqualTo("Light"));
        Assert.That(viewModel.Themes.Select(t => t.Theme), Is.EquivalentTo(Enum.GetValues<AppTheme>()));

        viewModel.Theme = viewModel.Themes.Single(t => t.Theme == AppTheme.Dark);
        Assert.That(_themes.Applied, Is.Empty);

        viewModel.SaveCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(_themes.Applied, Is.EqualTo(new[] { AppTheme.Dark }));
            Assert.That(_store.File.Theme, Is.EqualTo(AppTheme.Dark));
            Assert.That(_current.Theme, Is.EqualTo(AppTheme.Dark));
        });
    }

    [Test]
    public void Change_KeepOld_OrRemove()
    {
        var viewModel = CreateViewModel();
        var key = viewModel.Providers[0].Key;

        key.ChangeCommand.Execute(null);
        Assert.That((key.IsChanging, key.WillBeRemoved), Is.EqualTo((true, true)), "the window warns");
        key.NewKey = "other";
        Assert.That(key.WillBeRemoved, Is.False);
        key.KeepSavedKeyCommand.Execute(null);
        Assert.That((key.IsChanging, key.Key), Is.EqualTo((false, "claude-key")));

        key.ChangeCommand.Execute(null);
        viewModel.SaveCommand.Execute(null);
        Assert.That(_current.Credentials[LlmProvider.Anthropic].HasApiKey, Is.False);
    }

    [Test]
    public void Save_Fails_ShowsErrorAndChangesNothing()
    {
        var viewModel = CreateViewModel();
        viewModel.Saved += () => Assert.Fail("The window must stay open.");
        viewModel.SpeechKey.NewKey = "speech-key";
        _store.Error = new IOException("The file is in use.");

        viewModel.SaveCommand.Execute(null);

        Assert.That(viewModel.Error, Does.Contain("The file is in use."));
        Assert.That(_themes.Applied, Is.Empty);
        Assert.That(_current.Speech.HasApiKey, Is.False);
    }

    [Test]
    public async Task Check_UsesTheEnteredKeyAndId_WithoutSaving()
    {
        var viewModel = CreateViewModel();
        var gemini = viewModel.Providers[1];
        gemini.Key.NewKey = "new-key";
        gemini.Models[0].Id = "gemini-5";

        await gemini.Key.CheckCommand.ExecuteAsync(null);
        await viewModel.Providers[0].Key.CheckCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(_checker.Checked, Is.EqualTo(new[] { "gemini-5 new-key", "claude-opus-5-5 claude-key" }));
            Assert.That((gemini.Key.MessageKind, gemini.Key.Message), Is.EqualTo((MessageKind.Success, "The key works.")));
            Assert.That(_store.Saves, Is.Zero);
        });

        gemini.Models[0].Id = "gemini-6";
        Assert.That(gemini.Key.Message, Is.Empty, "the result was for another ID");
    }

    [Test]
    public async Task Check_Fails_ShowsTheReason()
    {
        _checker.Result = new KeyCheckResult(false, "Google doesn't accept this key.");
        var viewModel = CreateViewModel();
        viewModel.SpeechKey.NewKey = "wrong";

        await viewModel.SpeechKey.CheckCommand.ExecuteAsync(null);

        Assert.That((viewModel.SpeechKey.MessageKind, viewModel.SpeechKey.Message),
            Is.EqualTo((MessageKind.Error, "Google doesn't accept this key.")));
    }

    [Test]
    public async Task Check_KeyChangedMeanwhile_LateResultIsNotShown()
    {
        _checker.Wait = new TaskCompletionSource();
        var key = CreateViewModel().SpeechKey;
        key.NewKey = "first";

        var checking = key.CheckCommand.ExecuteAsync(null);
        key.NewKey = "second";
        _checker.Wait.SetResult();
        await checking.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(key.Message, Is.Empty);
    }

    private SettingsViewModel CreateViewModel() =>
        new(_store, _current, _checker, _checker, _themes, NullLogger<SettingsViewModel>.Instance);

    private sealed class FakeThemes : IThemeService
    {
        public List<AppTheme> Applied { get; } = [];

        public void Apply(AppTheme theme) => Applied.Add(theme);
    }

    private sealed class FakeStore : ISettingsStore
    {
        public AppSettings File { get; private set; } = AppSettings.CreateDefault();

        public Exception? Error { get; set; }

        public int Saves { get; private set; }

        public AppSettings Load() => File;

        public void Save(AppSettings settings)
        {
            if (Error is not null)
            {
                throw Error;
            }

            Saves++;
            File = settings;
        }
    }

    private sealed class FakeChecker : ILlmKeyChecker, ISpeechKeyChecker
    {
        public List<string> Checked { get; } = [];

        public KeyCheckResult Result { get; set; } = KeyCheckResult.Success;

        public TaskCompletionSource? Wait { get; set; }

        public Task<KeyCheckResult> CheckAsync(LlmModel model, string apiKey, CancellationToken cancellationToken = default) =>
            CheckAsync($"{model.Id} {apiKey}", cancellationToken);

        public async Task<KeyCheckResult> CheckAsync(string apiKey, CancellationToken cancellationToken = default)
        {
            Checked.Add(apiKey);
            if (Wait is not null)
            {
                await Wait.Task;
            }

            return Result;
        }
    }
}
