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

    /// <summary>Generates the whole audio, for listening and for the final file.</summary>
    public Task<AudioResult> GenerateAsync(
        ExerciseDocument exercise, AudioSettings settings, IProgress<AudioProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        return RunAsync(exercise, settings, settings.SecondsBetweenSentences, progress,
            requests => requests.Where(r => settings.IncludeNarrator || r.SpeakerId != Speaker.NarratorId), cancellationToken);
    }

    /// <summary>Generates the first sentence of one speaker, so the user can hear the voice.</summary>
    public Task<AudioResult> GenerateSampleAsync(
        ExerciseDocument exercise, AudioSettings settings, string speakerId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        return RunAsync(exercise, settings, 0, null,
            requests => requests.Where(r => r.SpeakerId == speakerId).Take(1), cancellationToken);
    }

    private async Task<AudioResult> RunAsync(
        ExerciseDocument exercise, AudioSettings settings, int secondsBetweenSentences, IProgress<AudioProgress>? progress,
        Func<IEnumerable<(string SpeakerId, SpeechRequest Request)>, IEnumerable<(string SpeakerId, SpeechRequest Request)>> select,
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

        var sentences = select(
            from segment in exercise.Segments
            from text in SentenceSplitter.Split(segment.Text, exercise.Language)
            select (segment.Speaker, new SpeechRequest(text, exercise.Language, voices[segment.Speaker], Math.Round(settings.Speed, 2))))
            .Select(sentence => sentence.Request)
            .ToList();
        if (sentences.Count == 0)
        {
            return Fail(AudioStatus.NothingToRead, "There is no sentence to read.");
        }

        try
        {
            var sounds = await SpeakAsync(sentences, progress, cancellationToken).ConfigureAwait(false);
            return new AudioResult(AudioStatus.Success, $"The audio is ready: {sentences.Count} sentence(s).",
                AudioComposer.Compose([.. sentences.Select(sentence => sounds[sentence])], secondsBetweenSentences));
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
