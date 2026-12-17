namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>The provider's API failed: network, authentication, rate limit, server error, or a cut-off answer.</summary>
public sealed class LlmApiException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>The provider doesn't accept the API key.</summary>
    public static LlmApiException KeyRejected(string provider, Exception exception) =>
        new($"{provider} doesn't accept this key.", exception);

    /// <summary>The key is fine, but the model ID is wrong, or the key may not use this model.</summary>
    public static LlmApiException ModelUnknown(string provider, string modelId, Exception exception) =>
        new($"{provider} has no model \"{modelId}\" for this key. Check the model ID.", exception);

    /// <summary>The model reached <see cref="LlmRequest.MaxOutputTokens"/> before its answer was complete.</summary>
    public static LlmApiException AnswerCutOff(LlmRequest request) => new(
        $"The model's answer was cut off at the limit of {request.MaxOutputTokens} tokens. " +
        $"Increase maxOutputTokens for {request.ModelId} in settings.json.");
}
