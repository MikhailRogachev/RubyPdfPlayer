using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.UI.Services;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>
/// The Audio column: voices, speed, time between sentences, listening and saving for the exercise that is open.
/// Only one thing runs at a time: a new one stops the one before.
/// </summary>
public sealed partial class AudioViewModel(
    AudioService audioService,
    IAudioSettingsStore settingsStore,
    IAudioPlayer player,
    IMp3Writer mp3Writer,
    IDialogService dialogs,
    AudioFolder folder,
    ILogger<AudioViewModel> logger) : ObservableObject
{
    private ExerciseDocument? _exercise;
    private List<SpeakerVoice> _allSpeakers = [];
    private Dictionary<string, string> _voices = [];
    private CancellationTokenSource _cancellation = new();
    private Task _running = Task.CompletedTask;
    private bool _loading;

    /// <summary>A message for the line at the bottom of the window.</summary>
    public event Action<MessageKind, string>? MessageChanged;

    /// <summary>The column is shown only while an exercise is open.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>The speakers whose voices are used: the narrator only when it is included.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SpeakerVoice> Speakers { get; private set; } = [];

    /// <summary>Whether the exercise has any text of the narrator.</summary>
    [ObservableProperty]
    public partial bool HasNarrator { get; private set; }

    [ObservableProperty]
    public partial bool IncludeNarrator { get; set; }

    [ObservableProperty]
    public partial double Speed { get; set; }

    [ObservableProperty]
    public partial int SecondsBetweenSentences { get; set; }

    /// <summary>Whether audio is generated, played or saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(SaveAudioCommand))]
    public partial bool IsWorking { get; private set; }

    public bool IsIdle => !IsWorking;

    /// <summary>While a file is saved, nothing may stop it by accident: samples and other exercises are locked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPlaySample))]
    [NotifyCanExecuteChangedFor(nameof(PlaySampleCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanPlaySample => !IsSaving;

    /// <summary>Shows the saved choices of an exercise, or suggested voices and defaults.</summary>
    public void Open(ExerciseDocument exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        Close();

        AudioSettings settings;
        try
        {
            settings = settingsStore.Load(exercise);
        }
        catch (TooManySpeakersException ex)
        {
            logger.LogWarning(ex, "No audio for {Pdf}", exercise.SourcePdf);
            MessageChanged?.Invoke(MessageKind.Error, ex.Message);
            return;
        }

        _loading = true;
        _exercise = exercise;
        _voices = settings.Voices;
        var withText = exercise.Segments.Select(segment => segment.Speaker).ToHashSet();
        _allSpeakers =
        [
            .. exercise.Speakers
                .Where(speaker => withText.Contains(speaker.Id))
                .DistinctBy(speaker => speaker.Id)
                .Select(speaker => new SpeakerVoice(speaker, _voices[speaker.Id], ChangeVoice)),
        ];
        HasNarrator = _allSpeakers.Any(row => row.Speaker.IsNarrator);
        IncludeNarrator = settings.IncludeNarrator;
        Speed = settings.Speed;
        SecondsBetweenSentences = settings.SecondsBetweenSentences;
        ShowSpeakers();
        IsOpen = true;
        _loading = false;
    }

    /// <summary>Stops the audio and hides the column.</summary>
    public void Close()
    {
        _cancellation.Cancel();
        _exercise = null;
        _allSpeakers = [];
        Speakers = [];
        IsOpen = false;
    }

    partial void OnIncludeNarratorChanged(bool value)
    {
        if (!_loading)
        {
            ShowSpeakers();
            SaveChoices();
        }
    }

    partial void OnSpeedChanged(double value) => SaveChoices();

    partial void OnSecondsBetweenSentencesChanged(int value) => SaveChoices();

    private void ShowSpeakers() =>
        Speakers = [.. _allSpeakers.Where(row => IncludeNarrator || !row.Speaker.IsNarrator)];

    private void ChangeVoice(SpeakerVoice changed)
    {
        _voices = VoiceAssigner.Change(_voices, changed.Speaker.Id, changed.Voice!.Name);
        foreach (var row in _allSpeakers)
        {
            row.Update(_voices[row.Speaker.Id]);
        }

        SaveChoices();
    }

    private void SaveChoices()
    {
        if (!_loading && _exercise is not null && !settingsStore.Save(_exercise, GetSettings()))
        {
            MessageChanged?.Invoke(MessageKind.Error, "Your choices for the audio can't be saved. The log file has the details.");
        }
    }

    private AudioSettings GetSettings() => new()
    {
        // The slider can give values such as 0.7999999.
        Speed = Math.Round(Speed, 1),
        SecondsBetweenSentences = SecondsBetweenSentences,
        IncludeNarrator = IncludeNarrator,
        Voices = new Dictionary<string, string>(_voices),
    };

    /// <summary>Plays the whole audio without creating a file.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ListenAsync() => RunAsync(async (exercise, settings, stop) =>
    {
        if (await GenerateAsync(exercise, settings, stop) is { } audio)
        {
            Show(MessageKind.Info, $"Playing the audio ({audio.Duration:m\\:ss}).", stop);
            await player.PlayAsync(audio.Samples!, stop);
            Show(MessageKind.Info, string.Empty, stop);
        }
    });

    /// <summary>Plays the first sentence of one speaker, so the user can hear the voice.</summary>
    [RelayCommand(CanExecute = nameof(CanPlaySample), AllowConcurrentExecutions = true)]
    private Task PlaySampleAsync(SpeakerVoice? row) => row is null ? Task.CompletedTask : RunAsync(async (exercise, settings, stop) =>
    {
        Show(MessageKind.Info, $"Preparing the voice of {row.Name}.", stop);
        var sample = await Task.Run(() => audioService.GenerateSampleAsync(exercise, settings, row.Speaker.Id, stop), CancellationToken.None);
        if (!sample.IsSuccess)
        {
            Show(MessageKind.Error, sample.Message, stop);
            return;
        }

        Show(MessageKind.Info, $"{row.Name}: {settings.Voices[row.Speaker.Id]}", stop);
        await player.PlayAsync(sample.Samples!, stop);
        Show(MessageKind.Info, string.Empty, stop);
    });

    /// <summary>Writes the final MP3 file. After listening, the sentences are ready already.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveAudioAsync()
    {
        if (_exercise is not { } open)
        {
            return;
        }

        var name = $"{Path.GetFileNameWithoutExtension(open.SourcePdf)}.{open.Language.ToCode()}.mp3";
        var path = Path.Combine(folder.Path, name);
        if (File.Exists(path) && !dialogs.Confirm("Replace the audio file?", $"{name} already exists. Replace it?"))
        {
            return;
        }

        IsSaving = true;
        try
        {
            await RunAsync(async (exercise, settings, stop) =>
            {
                if (await GenerateAsync(exercise, settings, stop) is { } audio)
                {
                    Show(MessageKind.Info, $"Saving {name}.", stop);
                    await Task.Run(() => mp3Writer.WriteAsync(audio.Samples!, path, stop), CancellationToken.None);
                    Show(MessageKind.Success, $"Saved the audio ({audio.Duration:m\\:ss}): {path}", stop);
                }
            });
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>Stops generating, playing or saving.</summary>
    [RelayCommand]
    private void Stop()
    {
        _cancellation.Cancel();
        MessageChanged?.Invoke(MessageKind.Info, string.Empty);
    }

    /// <summary>Generates the whole audio and shows the progress. Returns <c>null</c> after a failure.</summary>
    private async Task<AudioResult?> GenerateAsync(ExerciseDocument exercise, AudioSettings settings, CancellationToken stop)
    {
        // Late progress must not replace the message that follows.
        var finished = false;
        var gate = new object();
        var progress = new Progress<AudioProgress>(value =>
        {
            lock (gate)
            {
                if (!finished && value.Ready < value.Total)
                {
                    Show(MessageKind.Info, $"Preparing the audio: {value.Ready} of {value.Total} sentences.", stop);
                }
            }
        });

        var result = await Task.Run(() => audioService.GenerateAsync(exercise, settings, progress, stop), CancellationToken.None);
        lock (gate)
        {
            finished = true;
        }

        if (result.IsSuccess)
        {
            return result;
        }

        Show(MessageKind.Error, result.Message, stop);
        return null;
    }

    /// <summary>Stops what is running, waits until it has ended, and then starts the next.</summary>
    private Task RunAsync(Func<ExerciseDocument, AudioSettings, CancellationToken, Task> action)
    {
        if (_exercise is not { } exercise)
        {
            return Task.CompletedTask;
        }

        _cancellation.Cancel();
        var cancellation = _cancellation = new CancellationTokenSource();
        IsWorking = true;
        return _running = RunAfterAsync(_running, exercise, GetSettings(), action, cancellation);
    }

    /// <summary>Never throws, so the next one can wait for it.</summary>
    private async Task RunAfterAsync(
        Task previous, ExerciseDocument exercise, AudioSettings settings,
        Func<ExerciseDocument, AudioSettings, CancellationToken, Task> action, CancellationTokenSource cancellation)
    {
        try
        {
            await previous;
            cancellation.Token.ThrowIfCancellationRequested();
            await action(exercise, settings, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Stopped by the user, or replaced by something newer.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The audio of {Pdf} failed", exercise.SourcePdf);
            Show(MessageKind.Error, ex switch
            {
                AudioOutputException => ex.Message,
                IOException or UnauthorizedAccessException => $"The audio file can't be saved: {ex.Message}",
                _ => "The audio failed. The log file has the details.",
            }, cancellation.Token);
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                IsWorking = false;
            }
        }
    }

    /// <summary>Shows a message, unless the audio it belongs to was stopped.</summary>
    private void Show(MessageKind kind, string message, CancellationToken stop)
    {
        if (!stop.IsCancellationRequested)
        {
            MessageChanged?.Invoke(kind, message);
        }
    }
}

/// <summary>The folder for the final audio files.</summary>
public sealed record AudioFolder(string Path);
