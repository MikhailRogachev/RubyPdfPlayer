using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>
/// Calls Claude through Anthropic's official C# SDK.
/// The PDF is sent as a document, and structured output makes the answer follow <see cref="ExerciseResponseSchema"/>.
/// Server-side fallback is on: if the model declines, the API retries on its recommended fallback model.
/// </summary>
public sealed class AnthropicLlmProvider : ILlmProvider
{
    private const string FallbackBeta = "server-side-fallback-2026-07-01";

    // Up to 10,000 characters of text plus JSON structure fits well within this.
    private const int MaxTokens = 16000;

    public LlmProvider Provider => LlmProvider.Anthropic;

    public async Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var client = new AnthropicClient { ApiKey = request.ApiKey };

        var parameters = new MessageCreateParams
        {
            Model = request.ModelId,
            MaxTokens = MaxTokens,
            Betas = [FallbackBeta],
            Fallbacks = new Default(),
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
            throw new LlmApiException("The model's answer was cut off because it was too long.");
        }

        var json = string.Concat(response.Content
            .Select(block => block.TryPickText(out var text) ? text.Text : null)
            .Where(text => text is not null));

        return LlmResponse.FromJson(json);
    }
}
