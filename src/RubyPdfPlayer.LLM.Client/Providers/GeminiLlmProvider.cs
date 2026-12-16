using Google.GenAI;
using Google.GenAI.Types;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>
/// Calls Gemini through Google's official .NET SDK (Google.GenAI).
/// The PDF is sent inline, and JSON output mode makes the answer follow <see cref="ExerciseResponseSchema"/>.
/// </summary>
public sealed class GeminiLlmProvider : ILlmProvider
{
    public LlmProvider Provider => LlmProvider.Google;

    public async Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var client = new Google.GenAI.Client(apiKey: request.ApiKey);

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
            ResponseMimeType = "application/json",
            ResponseJsonSchema = ExerciseResponseSchema.AsElement(),
        };

        GenerateContentResponse response;
        try
        {
            response = await client.Models.GenerateContentAsync(request.ModelId, content, config, cancellationToken);
        }
        catch (ApiException ex)
        {
            throw new LlmApiException($"The Gemini API call failed: {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmApiException($"The Gemini API can't be reached: {ex.Message}", ex);
        }

        if (response.PromptFeedback?.BlockReason is { } blockReason)
        {
            return LlmResponse.Refused($"The model declined to process this PDF ({blockReason}).");
        }

        var candidate = response.Candidates?.FirstOrDefault();
        if (candidate?.FinishReason == FinishReason.MaxTokens)
        {
            throw LlmApiException.AnswerCutOff(request);
        }

        var finishReason = candidate?.FinishReason;
        if (finishReason == FinishReason.Safety
            || finishReason == FinishReason.Recitation
            || finishReason == FinishReason.ProhibitedContent)
        {
            return LlmResponse.Refused($"The model declined to process this PDF ({finishReason}).");
        }

        return LlmResponse.FromJson(response.Text ?? string.Empty);
    }
}
