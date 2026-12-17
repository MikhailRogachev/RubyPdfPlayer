using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>
/// Calls Gemini through Google's official .NET SDK (Google.GenAI).
/// The PDF is sent inline, and JSON output mode makes the answer follow <see cref="ExerciseResponseSchema"/>.
/// The answer is streamed: a connection that is silent for a long time is often closed by a proxy or VPN.
/// When Gemini is busy or the connection is closed, it tries again up to <see cref="MaxRetries"/> times.
/// </summary>
/// <param name="logger">Logs every retry.</param>
/// <param name="baseUrl">Another address than Google's, for tests.</param>
/// <param name="retryDelay">The wait before the first retry; the second one waits twice as long.</param>
public sealed class GeminiLlmProvider(
    ILogger<GeminiLlmProvider>? logger = null, string? baseUrl = null, TimeSpan? retryDelay = null) : ILlmProvider
{
    public const int MaxRetries = 2;

    private const int ServiceUnavailable = 503;

    private readonly ILogger _logger = logger ?? NullLogger<GeminiLlmProvider>.Instance;
    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(3);

    public LlmProvider Provider => LlmProvider.Google;

    public async Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        for (var retry = 1; ; retry++)
        {
            try
            {
                return await CallAsync(request, cancellationToken);
            }
            catch (TemporaryException ex) when (retry <= MaxRetries && !cancellationToken.IsCancellationRequested)
            {
                var delay = _retryDelay * retry;
                _logger.LogWarning(ex.InnerException, "{Message} Retry {Retry} of {MaxRetries} in {Seconds} s",
                    ex.Message, retry, MaxRetries, delay.TotalSeconds);
                await Task.Delay(delay, cancellationToken);
            }
            catch (TemporaryException ex)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new LlmApiException(ex.Message, ex.InnerException);
            }
        }
    }

    private async Task<LlmResponse> CallAsync(LlmRequest request, CancellationToken cancellationToken)
    {
        using var client = CreateClient(request.ApiKey);

        var content = new Content
        {
            Role = "user",
            Parts =
            [
                new Part { InlineData = new Blob { MimeType = "application/pdf", Data = request.PdfBytes } },
                new Part { Text = request.UserPrompt },
            ],
        };

        var config = new GenerateContentConfig
        {
            SystemInstruction = new Content { Parts = [new Part { Text = request.SystemPrompt }] },
            MaxOutputTokens = request.MaxOutputTokens,
            ThinkingConfig = new ThinkingConfig { ThinkingLevel = ThinkingLevel.Medium },
            ResponseMimeType = "application/json",
            ResponseJsonSchema = ExerciseResponseSchema.AsElement(),
        };

        var text = new StringBuilder();
        FinishReason? finishReason = null;
        var time = Stopwatch.StartNew();
        try
        {
            var stream = client.Models.GenerateContentStreamAsync(request.ModelId, content, config, cancellationToken);
            await foreach (var part in stream.WithCancellation(cancellationToken))
            {
                if (part.PromptFeedback?.BlockReason is { } blockReason)
                {
                    return LlmResponse.Refused($"The model declined to process this PDF ({blockReason}).");
                }

                if (part.Candidates?.FirstOrDefault() is { } candidate)
                {
                    text.Append(part.Text);
                    finishReason = candidate.FinishReason ?? finishReason;
                }
            }
        }
        catch (ApiException ex) when (ex.StatusCode == ServiceUnavailable)
        {
            throw new TemporaryException("Gemini is busy at the moment. Try again in a few minutes or choose another model.", ex);
        }
        catch (ApiException ex) when (ex.StatusCode >= 500)
        {
            throw new TemporaryException($"The Gemini API call failed: {ex.Message}", ex);
        }
        catch (ApiException ex)
        {
            throw new LlmApiException($"The Gemini API call failed: {ex.Message}", ex);
        }
        catch (HttpRequestException ex) when (ex.InnerException is not IOException)
        {
            // For example, there is no internet connection.
            throw new LlmApiException($"The Gemini API can't be reached: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
        {
            throw ConnectionClosed(time.Elapsed, ex);
        }

        // The last part always has a reason. Without one, the answer isn't complete.
        if (finishReason is null)
        {
            throw ConnectionClosed(time.Elapsed, null);
        }

        if (finishReason == FinishReason.MaxTokens)
        {
            throw LlmApiException.AnswerCutOff(request);
        }

        if (finishReason == FinishReason.Safety
            || finishReason == FinishReason.Recitation
            || finishReason == FinishReason.ProhibitedContent)
        {
            return LlmResponse.Refused($"The model declined to process this PDF ({finishReason}).");
        }

        return LlmResponse.FromJson(text.ToString());
    }

    public async Task CheckAsync(string modelId, string apiKey, CancellationToken cancellationToken = default)
    {
        using var client = CreateClient(apiKey);
        try
        {
            await client.Models.GetAsync(modelId, cancellationToken: cancellationToken);
        }
        catch (ApiException ex) when (ex.StatusCode == 404)
        {
            throw LlmApiException.ModelUnknown("Google", modelId, ex);
        }
        catch (ApiException ex) when (ex.StatusCode is 400 or 401 or 403)
        {
            // Google answers a wrong key with 400.
            throw LlmApiException.KeyRejected("Google", ex);
        }
        catch (ApiException ex)
        {
            throw new LlmApiException($"Google can't check the key now (error {ex.StatusCode}). Try again later.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new LlmApiException("Google can't be reached. Check the internet connection.", ex);
        }
    }

    private Google.GenAI.Client CreateClient(string apiKey) => new(
        apiKey: apiKey,
        httpOptions: new HttpOptions
        {
            BaseUrl = baseUrl,

            // Only this class retries, so the number of calls is known.
            RetryOptions = new HttpRetryOptions { Attempts = 1 },
        });

    private static TemporaryException ConnectionClosed(TimeSpan elapsed, Exception? exception) => new(
        $"The connection to Gemini was closed after {elapsed.TotalSeconds:0} seconds, before the answer was complete. "
        + "Try again. If you use a VPN or a proxy, try without it.", exception);

    /// <summary>A problem that can be gone at the next try. Its message is for the user.</summary>
    private sealed class TemporaryException(string message, Exception? innerException) : Exception(message, innerException);
}
