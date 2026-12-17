using Google.Cloud.TextToSpeech.V1;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio.Speech;

/// <summary>Checks the key of the speech service, for the settings window.</summary>
public interface ISpeechKeyChecker
{
    /// <summary>Asks the service for its list of voices. Speaks nothing. Never logs the key.</summary>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    Task<KeyCheckResult> CheckAsync(string apiKey, CancellationToken cancellationToken = default);
}

/// <param name="createClient">Creates a client for a key.</param>
public sealed class SpeechKeyChecker(
    Func<string, TextToSpeechClient> createClient, TimeProvider timeProvider, ILogger<SpeechKeyChecker> logger) : ISpeechKeyChecker
{
    public async Task<KeyCheckResult> CheckAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new KeyCheckResult(false, "Enter a key first.");
        }

        using var timeout = new CancellationTokenSource(KeyCheckResult.Timeout, timeProvider);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            await createClient(apiKey).ListVoicesAsync("de-DE", stop.Token).ConfigureAwait(false);
            return KeyCheckResult.Success;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception ex) when (ex is OperationCanceledException || stop.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Checking the key of the speech service took too long");
            return new KeyCheckResult(false, "Google took too long to answer. Try again later.");
        }
        catch (Exception ex) when (ex is RpcException or HttpRequestException)
        {
            logger.LogWarning(ex, "The key check of the speech service failed");
            return new KeyCheckResult(false, (ex as RpcException)?.StatusCode switch
            {
                StatusCode.InvalidArgument or StatusCode.Unauthenticated => "Google doesn't accept this key.",

                // For example, the Text-to-Speech API is not enabled in the Google Cloud project.
                StatusCode.PermissionDenied => $"This key can't be used for the voices: {((RpcException)ex).Status.Detail}",
                _ => "Google can't be reached. Check the internet connection or try again later.",
            });
        }
    }
}
