using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Audio.Sentences;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio.Tests;

[TestFixture]
public class AudioServiceTests
{
    private FakeSynthesizer _synthesizer = null!;
    private ExerciseDocument _exercise = null!;
    private AudioSettings _settings = null!;
    private AudioService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _synthesizer = new FakeSynthesizer();
        _exercise = TestExercise.Create();
        _settings = new AudioSettings { SecondsBetweenSentences = 0, Voices = new() { ["S1"] = "Orus", ["S2"] = "Leda" } };
        _service = CreateService(TimeProvider.System);
    }

    [Test]
    public async Task Generate_SentencesInOrderWithVoiceOfTheSpeaker()
    {
        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(AudioStatus.Success), result.Message);
            Assert.That(Spoken(result), Is.EqualTo("Orus: Guten Tag.|Orus: Wie geht es dir?|Leda: Sehr gut!|"));
            Assert.That(_synthesizer.Requests.Select(r => r.Language), Is.All.EqualTo(ExerciseLanguage.De));
        });
    }

    [Test]
    public async Task Generate_WithNarrator_ReadsItInItsOwnVoice()
    {
        _settings.IncludeNarrator = true;

        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(Spoken(result), Does.Match("^(?!Orus|Leda)[A-Za-z]+: Im Café\\|Orus: Guten Tag"));
    }

    [Test]
    public async Task Generate_AddsThePause()
    {
        _settings.SecondsBetweenSentences = 2;

        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(result.Duration.TotalSeconds, Is.EqualTo(6).Within(0.1));
    }

    [Test]
    public async Task Generate_Repeats_ReadsEverySentenceAgainWithAPause()
    {
        _settings.Repeats = 2;
        _settings.SecondsBetweenSentences = 1;

        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(result.Duration.TotalSeconds, Is.EqualTo(6).Within(0.1));
        Assert.That(_synthesizer.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task Generate_LongerThanTheLimit_IsTooLong()
    {
        _settings.Repeats = 5;
        _settings.SecondsBetweenSentences = 20;
        _exercise.Segments = [.. Enumerable.Repeat(new Segment("S1", "Ja."), 80)];

        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(result.Status, Is.EqualTo(AudioStatus.TooLong));
        Assert.That(result.Message, Does.Contain("2 hours"));
    }

    [Test]
    public async Task Prepare_ThenOneSentence_ComesFromTheCache()
    {
        _settings.SecondsBetweenSentences = 5;
        var prepared = await _service.PrepareAsync(_exercise, _settings);
        Assert.That((prepared.Status, prepared.Samples), Is.EqualTo((AudioStatus.Success, (byte[]?)null)));

        var sentences = AudioService.GetSentences(_exercise);
        var result = await _service.GenerateSentenceAsync(_exercise, _settings, sentences[2]);

        Assert.That(Spoken(result), Is.EqualTo("Orus: Wie geht es dir?|"));
        Assert.That(_synthesizer.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public void GetSentences_KnowTheirPlace()
    {
        Assert.That(AudioService.GetSentences(_exercise), Is.EqualTo(new ExerciseSentence[]
        {
            new(0, 0, "N", "Im Café"),
            new(1, 1, "S1", "Guten Tag."),
            new(2, 1, "S1", "Wie geht es dir?"),
            new(3, 2, "S2", "Sehr gut!"),
        }));
    }

    [Test]
    public async Task Generate_Again_UsesTheCache()
    {
        await _service.GenerateAsync(_exercise, _settings);
        _settings.SecondsBetweenSentences = 5;

        await _service.GenerateAsync(_exercise, _settings);

        Assert.That(_synthesizer.Requests, Has.Count.EqualTo(3), "a new pause needs no new sentence");
    }

    [Test]
    public async Task Generate_OtherVoice_SpeaksOnlyThisSpeakerAgain()
    {
        await _service.GenerateAsync(_exercise, _settings);
        _synthesizer.Requests.Clear();
        _settings.Voices["S2"] = "Kore";

        await _service.GenerateAsync(_exercise, _settings);

        Assert.That(_synthesizer.Requests.Select(r => r.Voice), Is.EqualTo(new[] { "Kore" }));
    }

    [Test]
    public async Task Generate_OtherSpeed_SpeaksAllAgain()
    {
        await _service.GenerateAsync(_exercise, _settings);
        _synthesizer.Requests.Clear();
        _settings.Speed = 0.7;

        await _service.GenerateAsync(_exercise, _settings);

        Assert.That(_synthesizer.Requests.Select(r => r.Speed), Is.EqualTo(new[] { 0.7, 0.7, 0.7 }));
    }

    [Test]
    public async Task Generate_SameSentenceTwice_IsSpokenOnce()
    {
        _exercise.Segments = [new("S1", "Ja. Ja."), new("S1", "Ja.")];

        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(_synthesizer.Requests, Has.Count.EqualTo(1));
        Assert.That(Spoken(result), Is.EqualTo("Orus: Ja.|Orus: Ja.|Orus: Ja.|"));
    }

    [Test]
    public async Task Generate_ReportsProgress()
    {
        var progress = new FakeProgress();

        await _service.GenerateAsync(_exercise, _settings, progress);

        Assert.That(progress.Values, Is.EquivalentTo(Enumerable.Range(0, 4).Select(ready => new AudioProgress(ready, 3))));
    }

    [Test]
    public async Task Sample_FirstSentenceOfTheSpeaker_IsReusedForTheAudio()
    {
        _settings.SecondsBetweenSentences = 5;

        var sample = await _service.GenerateSampleAsync(_exercise, _settings, "S1");
        Assert.That(Spoken(sample), Is.EqualTo("Orus: Guten Tag.|"), "without a pause");

        await _service.GenerateAsync(_exercise, _settings);
        Assert.That(_synthesizer.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task NoApiKey_TellsWhereToAddIt()
    {
        _synthesizer.IsConfigured = false;

        var result = await _service.GenerateAsync(_exercise, _settings);

        AssertFailed(result, AudioStatus.NoApiKey, "in the settings");
        Assert.That(_synthesizer.Requests, Is.Empty);
    }

    [Test]
    public async Task OnlyNarratorAndNotIncluded_IsNothingToRead()
    {
        _exercise.Segments = [new("N", "Im Café")];

        AssertFailed(await _service.GenerateAsync(_exercise, _settings), AudioStatus.NothingToRead, "no sentence");
    }

    [Test]
    public async Task TooManySpeakers_IsReported()
    {
        _exercise.Speakers = [.. Enumerable.Range(1, 31).Select(i => new Speaker($"S{i}", "x", Gender.Unknown))];

        AssertFailed(await _service.GenerateAsync(_exercise, _settings), AudioStatus.TooManySpeakers, "30 voices");
    }

    [Test]
    public async Task SpeechFails_IsReported_AndReadySentencesAreKept()
    {
        _synthesizer.Error = request => request.Voice == "Leda" ? new SpeechException("The quota is used up.") : null;
        AssertFailed(await _service.GenerateAsync(_exercise, _settings), AudioStatus.SpeechError, "quota");

        _synthesizer.Error = null;
        var result = await _service.GenerateAsync(_exercise, _settings);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_synthesizer.Requests.Count(r => r.Voice == "Orus"), Is.EqualTo(2));
    }

    [Test]
    public async Task ServiceNeverAnswers_IsTimedOut()
    {
        _synthesizer.NeverAnswers = true;
        var service = CreateService(new FastTimeProvider());

        var result = await service.GenerateAsync(_exercise, _settings).WaitAsync(TimeSpan.FromSeconds(10));

        AssertFailed(result, AudioStatus.TimedOut, "too long");
    }

    [Test]
    public async Task UserCancels_IsCancelled()
    {
        _synthesizer.NeverAnswers = true;
        using var cancellation = new CancellationTokenSource();

        var running = _service.GenerateAsync(_exercise, _settings, cancellationToken: cancellation.Token);
        cancellation.Cancel();

        AssertFailed(await running.WaitAsync(TimeSpan.FromSeconds(10)), AudioStatus.Cancelled);
    }

    [Test]
    public void Cache_Full_RemovesTheOldest()
    {
        var cache = new SentenceCache(maxBytes: 4);
        SpeechRequest Request(string text) => new(text, ExerciseLanguage.De, "Kore", 1);
        cache.Add(Request("a"), [1, 1]);
        cache.Add(Request("b"), [2, 2]);
        cache.Add(Request("c"), [3, 3]);

        Assert.That(cache.Find(Request("a")), Is.Null);
        Assert.That(cache.Find(Request("b")), Is.EqualTo(new byte[] { 2, 2 }));
        Assert.That(cache.Find(Request("c")), Is.EqualTo(new byte[] { 3, 3 }));
    }

    [Test]
    public void AddAudio_WithSharedServices_ResolvesEverything()
    {
        using var services = new ServiceCollection()
            .AddSingleton(AppSettings.CreateDefault())
            .AddSingleton<IExerciseStore>(new JsonExerciseStore(Path.GetTempPath()))
            .AddLogging()
            .AddAudio()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.Multiple(() =>
        {
            Assert.That(services.GetRequiredService<AudioService>(), Is.Not.Null);
            Assert.That(services.GetRequiredService<IAudioSettingsStore>(), Is.Not.Null);
            Assert.That(services.GetRequiredService<ISpeechSynthesizer>().IsConfigured, Is.False);
        });
    }

    private AudioService CreateService(TimeProvider timeProvider) =>
        new(_synthesizer, new SentenceCache(), timeProvider, NullLogger<AudioService>.Instance);

    /// <summary>The fake speech is the text itself, so the result can be read.</summary>
    private static string Spoken(AudioResult result) => System.Text.Encoding.Unicode.GetString(result.Samples!);

    private static void AssertFailed(AudioResult result, AudioStatus status, string messagePart = "")
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(status), result.Message);
            Assert.That(result.Message, Does.Contain(messagePart));
            Assert.That(result.Samples, Is.Null);
        });
    }

    private sealed class FakeSynthesizer : ISpeechSynthesizer
    {
        public bool IsConfigured { get; set; } = true;

        public ConcurrentQueue<SpeechRequest> Requests { get; } = [];

        public Func<SpeechRequest, Exception?>? Error { get; set; }

        public bool NeverAnswers { get; set; }

        public async Task<byte[]> SynthesizeAsync(SpeechRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Enqueue(request);
            if (NeverAnswers)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            // Later sentences are ready first, to check that the order is kept.
            await Task.Delay(Math.Max(1, 30 - (request.Text.Length * 2)), CancellationToken.None);
            if (Error?.Invoke(request) is { } error)
            {
                // Fails after the other sentences are ready.
                await Task.Delay(300, CancellationToken.None);
                throw error;
            }

            return System.Text.Encoding.Unicode.GetBytes($"{request.Voice}: {request.Text}|");
        }
    }

    private sealed class FakeProgress : IProgress<AudioProgress>
    {
        public ConcurrentBag<AudioProgress> Values { get; } = [];

        public void Report(AudioProgress value) => Values.Add(value);
    }

    /// <summary>Every time limit runs out at once.</summary>
    private sealed class FastTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.FromMilliseconds(50), period);
    }
}
