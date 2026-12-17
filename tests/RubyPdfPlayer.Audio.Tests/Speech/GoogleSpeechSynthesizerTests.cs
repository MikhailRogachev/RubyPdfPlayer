using Google.Api.Gax.Grpc;
using Google.Cloud.TextToSpeech.V1;
using Google.Protobuf;
using Grpc.Core;
using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio.Tests.Speech;

[TestFixture]
public class GoogleSpeechSynthesizerTests
{
    private static readonly SpeechRequest Request = new("Guten Tag.", ExerciseLanguage.De, "Kore", 0.8);

    [TestCase(ExerciseLanguage.De, "de-DE")]
    [TestCase(ExerciseLanguage.En, "en-US")]
    [TestCase(ExerciseLanguage.Ru, "ru-RU")]
    public async Task Synthesize_SendsTextVoiceAndSpeed(ExerciseLanguage language, string locale)
    {
        var client = new FakeClient { Audio = WavFile.Write([1, 2]) };

        var samples = await new GoogleSpeechSynthesizer(client).SynthesizeAsync(Request with { Language = language });

        var sent = client.LastRequest!;
        Assert.Multiple(() =>
        {
            Assert.That(samples, Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(sent.Input.Text, Is.EqualTo("Guten Tag."));
            Assert.That(sent.Voice.LanguageCode, Is.EqualTo(locale));
            Assert.That(sent.Voice.Name, Is.EqualTo($"{locale}-Chirp3-HD-Kore"));
            Assert.That(sent.AudioConfig.SpeakingRate, Is.EqualTo(0.8));
            Assert.That(sent.AudioConfig.AudioEncoding, Is.EqualTo(AudioEncoding.Linear16));
        });
    }

    [Test]
    public void Synthesize_ServiceError_IsSpeechException()
    {
        var client = new FakeClient { Error = new RpcException(new Status(StatusCode.InvalidArgument, "API key not valid.")) };

        var ex = Assert.ThrowsAsync<SpeechException>(() => new GoogleSpeechSynthesizer(client).SynthesizeAsync(Request));

        Assert.That(ex!.Message, Does.Contain("API key not valid."));
    }

    [Test]
    public void Synthesize_DeadlineExceeded_IsATimeout()
    {
        var client = new FakeClient { Error = new RpcException(new Status(StatusCode.DeadlineExceeded, "late")) };

        Assert.ThrowsAsync<OperationCanceledException>(() => new GoogleSpeechSynthesizer(client).SynthesizeAsync(Request));
    }

    [Test]
    public void Synthesize_UnusableAudio_IsSpeechException()
    {
        var client = new FakeClient { Audio = [1, 2, 3] };

        Assert.ThrowsAsync<SpeechException>(() => new GoogleSpeechSynthesizer(client).SynthesizeAsync(Request));
    }

    [Test]
    public void IsConfigured_NeedsTheSpeechKey_NotTheGeminiKey()
    {
        var settings = AppSettings.CreateDefault();
        settings.Credentials[LlmProvider.Google].ApiKey = "gemini";
        Assert.That(new GoogleSpeechSynthesizer(settings).IsConfigured, Is.False);

        settings.Speech.ApiKey = "speech";
        Assert.That(new GoogleSpeechSynthesizer(settings).IsConfigured, Is.True);
    }

    [Test]
    public void IsConfigured_FollowsChangedSettings()
    {
        var settings = AppSettings.CreateDefault();
        var synthesizer = new GoogleSpeechSynthesizer(settings);
        Assert.That(synthesizer.IsConfigured, Is.False);

        settings.CopyFrom(new AppSettings { Speech = new ProviderCredentials { ApiKey = "new" } });

        Assert.That(synthesizer.IsConfigured, Is.True);
    }

    /// <summary>
    /// Calls the real service, so it never runs in a plain <c>dotnet test</c>. Run it on purpose with
    /// RUBYPDF_SPEECH_API_KEY set: <c>dotnet test --filter "TestCategory=Live"</c>.
    /// </summary>
    [Test]
    [Explicit("Calls the real Google service.")]
    [Category("Live")]
    public async Task Live_SpeaksGerman()
    {
        var key = Environment.GetEnvironmentVariable("RUBYPDF_SPEECH_API_KEY");
        if (string.IsNullOrWhiteSpace(key))
        {
            Assert.Ignore("Set RUBYPDF_SPEECH_API_KEY to run this test.");
        }

        var settings = AppSettings.CreateDefault();
        settings.Speech.ApiKey = key!;

        var samples = await new GoogleSpeechSynthesizer(settings).SynthesizeAsync(Request);

        Assert.That(samples.Length, Is.GreaterThan(PcmFormat.BytesPerSecond / 4));
    }

    private sealed class FakeClient : TextToSpeechClient
    {
        public byte[] Audio { get; set; } = [];

        public RpcException? Error { get; set; }

        public SynthesizeSpeechRequest? LastRequest { get; private set; }

        public override Task<SynthesizeSpeechResponse> SynthesizeSpeechAsync(
            SynthesizeSpeechRequest request, CallSettings? callSettings = null)
        {
            LastRequest = request;
            return Error is null
                ? Task.FromResult(new SynthesizeSpeechResponse { AudioContent = ByteString.CopyFrom(Audio) })
                : Task.FromException<SynthesizeSpeechResponse>(Error);
        }
    }
}
