using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio.Sentences;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio;

/// <summary>
/// Turns an exercise into audio: split into sentences → give every speaker a voice → speak the sentences that are
/// not in the cache → join them with silence.
/// Never throws for expected problems: every outcome comes back as an <see cref="AudioResult"/> whose message the UI
/// shows to the user. Every failure is logged.
/// </summary>
public sealed class AudioService(
    ISpeechSynthesizer synthesizer,
    SentenceCache cache,
    TimeProvider timeProvider,
    ILogger<AudioService> logger)
{
    /// <summary>The longest time to wait for one sentence, including the client's own retries.</summary>
    public static readonly TimeSpan SentenceTimeout = TimeSpan.FromSeconds(60);

    private const int ParallelSentences = 4;

    /// <summary>A longer final file is refused: it would need too much memory, and nobody could practice with it.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(2);

    /// <summary>All sentences of the exercise in reading order, including those of the narrator.</summary>
    public static IReadOnlyList<ExerciseSentence> GetSentences(ExerciseDocument exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);

        return
        [
            .. exercise.Segments
                .SelectMany((segment, index) => SentenceSplitter.Split(segment.Text, exercise.Language)
                    .Select(text => (SegmentIndex: index, segment.Speaker, Text: text)))
                .Select((sentence, index) => new ExerciseSentence(index, sentence.SegmentIndex, sentence.Speaker, sentence.Text)),
        ];
    }

    /// <summary>Generates the whole audio for the final file: every sentence as often as the user wants, with silence.</summary>
    public Task<AudioResult> GenerateAsync(
        ExerciseDocument exercise, AudioSettings settings, IProgress<AudioProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        return RunAsync(exercise, settings, progress, sentence => settings.IncludeNarrator || !sentence.IsNarrator,
            sounds => Compose(sounds, settings), cancellationToken);
    }

    /// <summary>
    /// Generates all sentences without joining them. After this, <see cref="GenerateSentenceAsync"/> returns each of them at once.
    /// </summary>
    public Task<AudioResult> PrepareAsync(
        ExerciseDocument exercise, AudioSettings settings, IProgress<AudioProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        return RunAsync(exercise, settings, progress, sentence => settings.IncludeNarrator || !sentence.IsNarrator,
            sounds => new AudioResult(AudioStatus.Success, $"{sounds.Count} sentence(s) are ready."), cancellationToken);
    }

    /// <summary>Generates one sentence, once and without silence.</summary>
    public Task<AudioResult> GenerateSentenceAsync(
        ExerciseDocument exercise, AudioSettings settings, ExerciseSentence sentence, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(sentence);

        return RunAsync(exercise, settings, null, other => other.Index == sentence.Index, ComposeOne, cancellationToken);
    }

    /// <summary>Generates the first sentence of one speaker, so the user can hear the voice.</summary>
    public Task<AudioResult> GenerateSampleAsync(
        ExerciseDocument exercise, AudioSettings settings, string speakerId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        var first = GetSentences(exercise).FirstOrDefault(sentence => sentence.SpeakerId == speakerId);
        return RunAsync(exercise, settings, null, sentence => sentence == first, ComposeOne, cancellationToken);
    }

    private static AudioResult ComposeOne(IReadOnlyList<byte[]> sounds) =>
        new(AudioStatus.Success, "The sentence is ready.", sounds[0]);

    private AudioResult Compose(IReadOnlyList<byte[]> sounds, AudioSettings settings)
    {
        var seconds = settings.Repeats * sounds.Sum(
            sound => ((double)sound.Length / PcmFormat.BytesPerSecond) + settings.SecondsBetweenSentences);
        if (seconds > MaxDuration.TotalSeconds)
        {
            return Fail(AudioStatus.TooLong,
                $"The audio would be {seconds / 3600:0.0} hours long. The limit is {MaxDuration.TotalHours:0} hours. "
                + "Repeat the sentences less often or choose less time between them.");
        }

        return new AudioResult(AudioStatus.Success, $"The audio is ready: {sounds.Count} sentence(s).",
            AudioComposer.Compose(
                [.. sounds.SelectMany(sound => Enumerable.Repeat(sound, settings.Repeats))], settings.SecondsBetweenSentences));
    }

    private async Task<AudioResult> RunAsync(
        ExerciseDocument exercise, AudioSettings settings, IProgress<AudioProgress>? progress,
        Func<ExerciseSentence, bool> isIncluded, Func<IReadOnlyList<byte[]>, AudioResult> compose,
        CancellationToken cancellationToken)
    {
        if (!synthesizer.IsConfigured)
        {
            return Fail(AudioStatus.NoApiKey,
                $"The voices need a Google Cloud Text-to-Speech key. Add it as \"speech\" to {AppFolders.SettingsFile}, then start the application again.");
        }

        Dictionary<string, string> voices;
        try
        {
            voices = VoiceAssigner.Assign(GetSpeakers(exercise), settings.Voices);
        }
        catch (TooManySpeakersException ex)
        {
            return Fail(AudioStatus.TooManySpeakers, ex.Message);
        }

        var sentences = GetSentences(exercise)
            .Where(isIncluded)
            .Select(sentence => new SpeechRequest(
                sentence.Text, exercise.Language, voices[sentence.SpeakerId], Math.Round(settings.Speed, 2)))
            .ToList();
        if (sentences.Count == 0)
        {
            return Fail(AudioStatus.NothingToRead, "There is no sentence to read.");
        }

        try
        {
            var sounds = await SpeakAsync(sentences, progress, cancellationToken).ConfigureAwait(false);
            return compose([.. sentences.Select(sentence => sounds[sentence])]);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail(AudioStatus.Cancelled, "Cancelled.");
        }
        catch (OperationCanceledException ex)
        {
            return Fail(AudioStatus.TimedOut, "The speech service took too long to answer. Try again later.", ex);
        }
        catch (SpeechException ex)
        {
            return Fail(AudioStatus.SpeechError, ex.Message, ex);
        }
    }

    /// <summary>Returns the sound of every sentence, from the cache or from the speech service.</summary>
    private async Task<IReadOnlyDictionary<SpeechRequest, byte[]>> SpeakAsync(
        List<SpeechRequest> sentences, IProgress<AudioProgress>? progress, CancellationToken cancellationToken)
    {
        var sounds = new ConcurrentDictionary<SpeechRequest, byte[]>();
        var missing = new List<SpeechRequest>();
        foreach (var sentence in sentences.Distinct())
        {
            if (cache.Find(sentence) is { } samples)
            {
                sounds[sentence] = samples;
            }
            else
            {
                missing.Add(sentence);
            }
        }

        var total = sounds.Count + missing.Count;
        var ready = sounds.Count;
        progress?.Report(new AudioProgress(ready, total));

        // The first failure stops the other sentences. Finished ones stay in the cache for the next try.
        await Parallel.ForEachAsync(
            missing,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelSentences, CancellationToken = cancellationToken },
            async (sentence, stop) =>
            {
                using var timeout = new CancellationTokenSource(SentenceTimeout, timeProvider);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timeout.Token);
                var samples = await synthesizer.SynthesizeAsync(sentence, linked.Token).ConfigureAwait(false);
                cache.Add(sentence, samples);
                sounds[sentence] = samples;
                progress?.Report(new AudioProgress(Interlocked.Increment(ref ready), total));
            }).ConfigureAwait(false);

        return sounds;
    }

    /// <summary>The speakers of the exercise, and any that only a segment mentions in a hand-edited file.</summary>
    private static List<Speaker> GetSpeakers(ExerciseDocument exercise) =>
    [
        .. exercise.Speakers
            .Concat(exercise.Segments.Select(segment => new Speaker(segment.Speaker, segment.Speaker, Gender.Unknown)))
            .DistinctBy(speaker => speaker.Id),
    ];

    /// <summary>Logs the failure and returns it for the UI. Messages never contain the API key or the text.</summary>
    private AudioResult Fail(AudioStatus status, string message, Exception? exception = null)
    {
        var level = exception is not null ? LogLevel.Error
            : status == AudioStatus.Cancelled ? LogLevel.Information
            : LogLevel.Warning;
        logger.Log(level, exception, "Generating audio stopped with {Status}: {Message}", status, message);

        return new AudioResult(status, message);
    }
}
