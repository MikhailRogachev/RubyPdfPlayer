namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>The provider's API failed: network, authentication, rate limit, server error, or a cut-off answer.</summary>
public sealed class LlmApiException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>The model reached <see cref="LlmRequest.MaxOutputTokens"/> before its answer was complete.</summary>
    public static LlmApiException AnswerCutOff(LlmRequest request) => new(
        $"The model's answer was cut off at the limit of {request.MaxOutputTokens} tokens. " +
        $"Increase maxOutputTokens for {request.ModelId} in settings.json.");
}
