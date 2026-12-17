using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>
/// Calls Claude through Anthropic's official C# SDK.
/// The PDF is sent as a document, and structured output makes the answer follow <see cref="ExerciseResponseSchema"/>.
/// Server-side fallback stays off: if the model declines, no other model is used instead of the one the user chose.
/// </summary>
/// <param name="baseUrl">Another address than Anthropic's, for tests.</param>
public sealed class AnthropicLlmProvider(string? baseUrl = null) : ILlmProvider
{
    public LlmProvider Provider => LlmProvider.Anthropic;

    public async Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var client = CreateClient(request.ApiKey);

        var parameters = new MessageCreateParams
        {
            Model = request.ModelId,
            MaxTokens = request.MaxOutputTokens,
            System = request.SystemPrompt,
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = ExerciseResponseSchema.AsDictionary() },
            },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam>
                    {
                        new BetaRequestDocumentBlock
                        {
                            Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(request.PdfBytes) },
                        },
                        new BetaTextBlockParam { Text = request.UserPrompt },
                    },
                },
            ],
        };

        BetaMessage response;
        try
        {
            response = await client.Beta.Messages.Create(parameters, cancellationToken);
        }
        catch (AnthropicException ex)
        {
            throw new LlmApiException($"The Anthropic API call failed: {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmApiException($"The Anthropic API can't be reached: {ex.Message}", ex);
        }

        if (response.StopReason == "refusal")
        {
            var reason = response.StopDetails?.Explanation;
            return LlmResponse.Refused(string.IsNullOrWhiteSpace(reason) ? "The model declined to process this PDF." : reason);
        }

        if (response.StopReason == "max_tokens")
        {
            throw LlmApiException.AnswerCutOff(request);
        }

        var json = string.Concat(response.Content
            .Select(block => block.TryPickText(out var text) ? text.Text : null)
            .Where(text => text is not null));

        return LlmResponse.FromJson(json);
    }

    public async Task CheckAsync(string modelId, string apiKey, CancellationToken cancellationToken = default)
    {
        using var client = CreateClient(apiKey);
        try
        {
            await client.Models.Retrieve(modelId, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is AnthropicUnauthorizedException or AnthropicForbiddenException)
        {
            throw LlmApiException.KeyRejected("Anthropic", ex);
        }
        catch (AnthropicNotFoundException ex)
        {
            throw LlmApiException.ModelUnknown("Anthropic", modelId, ex);
        }
        catch (AnthropicApiException ex)
        {
            throw new LlmApiException($"Anthropic can't check the key now (error {(int)ex.StatusCode}). Try again later.", ex);
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException)
        {
            throw new LlmApiException("Anthropic can't be reached. Check the internet connection.", ex);
        }
    }

    private AnthropicClient CreateClient(string apiKey) =>
        baseUrl is null ? new() { ApiKey = apiKey } : new() { ApiKey = apiKey, BaseUrl = baseUrl, MaxRetries = 0 };
}
