using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio;
using RubyPdfPlayer.Audio.Sentences;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Sound;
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
    IFileExplorer explorer,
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

    /// <summary>How many times every sentence is read, in the application and in the MP3 file.</summary>
    [ObservableProperty]
    public partial int Repeats { get; set; } = 1;

    /// <summary>
    /// The <see cref="ExerciseSentence.Index"/> of the highlighted sentence: the one that is played, or that the user clicked.
    /// <b>Listen</b> starts there.
    /// </summary>
    [ObservableProperty]
    public partial int? CurrentSentence { get; private set; }

    /// <summary>Whether the sentences are played one after the other, so the user can pause.</summary>
    [ObservableProperty]
    public partial bool IsListening { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseText))]
    public partial bool IsPaused { get; private set; }

    /// <summary>The text on the pause button, with its access key.</summary>
    public string PauseText => IsPaused ? "_Continue" : "_Pause";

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
    [NotifyCanExecuteChangedFor(nameof(PlaySentenceCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanPlaySample => !IsSaving;

    /// <summary>Whether the open exercise has an MP3 file, so it can be shown in its folder.</summary>
    [ObservableProperty]
    public partial bool HasAudioFile { get; private set; }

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
        Repeats = settings.Repeats;
        HasAudioFile = File.Exists(GetAudioPath(exercise));
        ShowSpeakers();
        IsOpen = true;
        _loading = false;
    }

    /// <summary>Stops the audio and hides the column.</summary>
    public void Close()
    {
        _cancellation.Cancel();
        _exercise = null;
        CurrentSentence = null;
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

    partial void OnRepeatsChanged(int value) => SaveChoices();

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
        Repeats = Repeats,
        IncludeNarrator = IncludeNarrator,
        Voices = new Dictionary<string, string>(_voices),
    };

    /// <summary>Plays the sentences one after the other without creating a file, from the highlighted one to the end.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ListenAsync() => RunAsync(async (exercise, settings, stop) =>
    {
        // All sentences first, so there is no waiting between them.
        var ready = await GenerateAsync(progress => audioService.PrepareAsync(exercise, settings, progress, stop), stop);
        if (ready is null)
        {
            return;
        }

        stop.ThrowIfCancellationRequested();
        IsListening = true;
        try
        {
            await PlayAllAsync(exercise, stop);
        }
        finally
        {
            IsListening = false;
        }
    });

    /// <summary>The choices are read again for every sentence, so a change is heard from the next one.</summary>
    private async Task PlayAllAsync(ExerciseDocument exercise, CancellationToken stop)
    {
        var sentences = AudioService.GetSentences(exercise);
        var current = FindNext(CurrentSentence ?? 0) ?? FindNext(0);
        var played = 0;
        while (current is not null)
        {
            var sound = await GenerateSentenceAsync(exercise, current, stop);
            stop.ThrowIfCancellationRequested();
            if (!sound.IsSuccess)
            {
                Show(MessageKind.Error, sound.Message, stop);
                return;
            }

            CurrentSentence = current.Index;
            var included = sentences.Where(IsIncluded).ToList();
            Show(MessageKind.Info, $"Sentence {included.IndexOf(current) + 1} of {included.Count}.", stop);
            await player.PlayAsync(sound.Samples!, stop);

            var next = ++played < Repeats ? current : FindNext(current.Index + 1);
            if (next != current)
            {
                played = 0;
            }

            // After a change of the speed or a voice, the next sentence is generated while the user repeats this one.
            var prepared = next is null ? Task.CompletedTask : GenerateSentenceAsync(exercise, next, stop);
            if (SecondsBetweenSentences > 0)
            {
                await player.PlayAsync(new byte[SecondsBetweenSentences * PcmFormat.BytesPerSecond], stop);
            }

            await prepared;
            current = next;
        }

        stop.ThrowIfCancellationRequested();
        CurrentSentence = null;
        Show(MessageKind.Info, string.Empty, stop);

        bool IsIncluded(ExerciseSentence sentence) => IncludeNarrator || !sentence.IsNarrator;

        ExerciseSentence? FindNext(int index) => sentences.Skip(index).FirstOrDefault(IsIncluded);
    }

    private Task<AudioResult> GenerateSentenceAsync(ExerciseDocument exercise, ExerciseSentence sentence, CancellationToken stop)
    {
        var settings = GetSettings();
        return Task.Run(() => audioService.GenerateSentenceAsync(exercise, settings, sentence, stop), CancellationToken.None);
    }

    /// <summary>Pauses while listening, or continues at the same place.</summary>
    [RelayCommand]
    private void Pause()
    {
        if (!IsListening)
        {
            return;
        }

        IsPaused = !IsPaused;
        if (IsPaused)
        {
            player.Pause();
        }
        else
        {
            player.Resume();
        }
    }

    /// <summary>Plays only the sentence the user clicked, also one of the narrator.</summary>
    [RelayCommand(CanExecute = nameof(CanPlaySample), AllowConcurrentExecutions = true)]
    private Task PlaySentenceAsync(TextSentence? clicked)
    {
        if (_exercise is null || clicked?.Sentence is not { } sentence)
        {
            return Task.CompletedTask;
        }

        CurrentSentence = sentence.Index;
        return RunAsync(async (exercise, _, stop) =>
        {
            Show(MessageKind.Info, "Preparing the sentence.", stop);
            var sound = await GenerateSentenceAsync(exercise, sentence, stop);
            if (!sound.IsSuccess)
            {
                Show(MessageKind.Error, sound.Message, stop);
                return;
            }

            Show(MessageKind.Info, string.Empty, stop);
            await player.PlayAsync(sound.Samples!, stop);
        });
    }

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

        var path = GetAudioPath(open);
        var name = Path.GetFileName(path);
        if (File.Exists(path) && !dialogs.Confirm("Replace the audio file?", $"{name} already exists. Replace it?"))
        {
            return;
        }

        IsSaving = true;
        try
        {
            await RunAsync(async (exercise, settings, stop) =>
            {
                var result = await GenerateAsync(
                    progress => audioService.GenerateAsync(exercise, settings, progress, stop), stop);
                if (result is { } audio)
                {
                    Show(MessageKind.Info, $"Saving {name}.", stop);
                    await Task.Run(() => mp3Writer.WriteAsync(audio.Samples!, path, stop), CancellationToken.None);
                    HasAudioFile = true;
                    Show(MessageKind.Success, $"Saved the audio ({audio.Duration:m\\:ss}): {path}", stop);
                }
            });
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>Opens the folder with the MP3 file, with the file selected.</summary>
    [RelayCommand]
    private void ShowAudioFile()
    {
        if (_exercise is null)
        {
            return;
        }

        // The user can delete the file outside the application.
        var path = GetAudioPath(_exercise);
        HasAudioFile = File.Exists(path);
        if (!HasAudioFile)
        {
            MessageChanged?.Invoke(MessageKind.Error, "The audio file was deleted or moved. Save the audio again.");
        }
        else if (!explorer.ShowFile(path))
        {
            MessageChanged?.Invoke(MessageKind.Error, $"The folder can't be opened. The audio file is {path}");
        }
    }

    private string GetAudioPath(ExerciseDocument exercise) => Path.Combine(
        folder.Path, $"{Path.GetFileNameWithoutExtension(exercise.SourcePdf)}.{exercise.Language.ToCode()}.mp3");

    /// <summary>Stops generating, playing or saving. The next <b>Listen</b> starts from the beginning.</summary>
    [RelayCommand]
    private void Stop()
    {
        _cancellation.Cancel();
        CurrentSentence = null;
        MessageChanged?.Invoke(MessageKind.Info, string.Empty);
    }

    /// <summary>Generates all sentences and shows the progress. Returns <c>null</c> after a failure.</summary>
    /// <param name="generate">What <see cref="AudioService"/> has to do.</param>
    private async Task<AudioResult?> GenerateAsync(Func<IProgress<AudioProgress>, Task<AudioResult>> generate, CancellationToken stop)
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

        var result = await Task.Run(() => generate(progress), CancellationToken.None);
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
        IsPaused = false;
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
            player.Resume();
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
                IsPaused = false;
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
