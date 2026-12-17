using Google.Api.Gax;
using Google.Api.Gax.Grpc;
using Google.Api.Gax.Grpc.Rest;
using Google.Cloud.TextToSpeech.V1;
using Grpc.Core;
using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio.Speech;

/// <summary>Speaks with Google Cloud Text-to-Speech, through Google's official C# client.</summary>
public sealed class GoogleSpeechSynthesizer : ISpeechSynthesizer
{
    // The client's default is to try again without end, so a missing connection would look like a timeout.
    private static readonly TextToSpeechSettings ClientSettings = new()
    {
        SynthesizeSpeechSettings = CallSettings
            .FromExpiration(Expiration.FromTimeout(AudioService.SentenceTimeout))
            .WithRetry(RetrySettings.FromExponentialBackoff(
                maxAttempts: 3,
                initialBackoff: TimeSpan.FromMilliseconds(500),
                maxBackoff: TimeSpan.FromSeconds(5),
                backoffMultiplier: 2,
                retryFilter: RetrySettings.FilterForStatusCodes(StatusCode.Unavailable, StatusCode.ResourceExhausted))),
    };

    private readonly AppSettings? _settings;
    private readonly Lock _lock = new();
    private TextToSpeechClient? _client;
    private string? _clientKey;

    public GoogleSpeechSynthesizer(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
    }

    /// <summary>Uses an existing client, for tests.</summary>
    public GoogleSpeechSynthesizer(TextToSpeechClient client)
    {
        _client = client;
    }

    public bool IsConfigured => _settings is null || _settings.Speech.HasApiKey;

    internal static TextToSpeechClient CreateClient(string apiKey) => new TextToSpeechClientBuilder
    {
        ApiKey = apiKey.Trim(),
        Settings = ClientSettings,
        // Plain HTTPS requests: they also work behind proxies that block gRPC.
        GrpcAdapter = RestGrpcAdapter.Default,
    }.Build();

    /// <summary>The client for the current key. The user can change the key while the application runs.</summary>
    private TextToSpeechClient GetClient()
    {
        lock (_lock)
        {
            if (_settings is not null && (_client is null || _clientKey != _settings.Speech.ApiKey))
            {
                _clientKey = _settings.Speech.ApiKey;
                _client = CreateClient(_clientKey);
            }

            return _client!;
        }
    }

    public async Task<byte[]> SynthesizeAsync(SpeechRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var locale = GetLocale(request.Language);
        SynthesizeSpeechResponse response;
        try
        {
            response = await GetClient().SynthesizeSpeechAsync(
                new SynthesizeSpeechRequest
                {
                    Input = new SynthesisInput { Text = request.Text },
                    Voice = new VoiceSelectionParams { LanguageCode = locale, Name = $"{locale}-Chirp3-HD-{request.Voice}" },
                    AudioConfig = new AudioConfig
                    {
                        AudioEncoding = AudioEncoding.Linear16,
                        SampleRateHertz = PcmFormat.SampleRate,
                        SpeakingRate = request.Speed,
                    },
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (RpcException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(ex.Message, ex, cancellationToken);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
        {
            throw new OperationCanceledException(ex.Message, ex);
        }
        catch (Exception ex) when (ex is RpcException or HttpRequestException)
        {
            throw new SpeechException($"Google Text-to-Speech failed: {(ex as RpcException)?.Status.Detail ?? ex.Message}", ex);
        }

        try
        {
            return WavFile.ReadSamples(response.AudioContent.Span);
        }
        catch (InvalidDataException ex)
        {
            throw new SpeechException($"Google Text-to-Speech returned unusable audio: {ex.Message}", ex);
        }
    }

    private static string GetLocale(ExerciseLanguage language) => language switch
    {
        ExerciseLanguage.De => "de-DE",
        ExerciseLanguage.En => "en-US",
        ExerciseLanguage.Ru => "ru-RU",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };
}
