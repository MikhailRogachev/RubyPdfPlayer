using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>Sends a PDF and the prompt to one provider's API and returns the model's JSON.</summary>
public interface ILlmProvider
{
    LlmProvider Provider { get; }

    /// <exception cref="LlmApiException">The API call failed.</exception>
    /// <exception cref="OperationCanceledException">The call was cancelled.</exception>
    Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default);

    /// <summary>Asks for the details of the model, to see whether the key and the model ID work. Generates nothing.</summary>
    /// <exception cref="LlmApiException">The key or the model ID doesn't work, or the API can't be reached.</exception>
    /// <exception cref="OperationCanceledException">The call was cancelled.</exception>
    Task CheckAsync(string modelId, string apiKey, CancellationToken cancellationToken = default);
}

/// <summary>Picks the provider implementation for a model's <see cref="LlmProvider"/>.</summary>
public interface ILlmProviderFactory
{
    /// <exception cref="NotSupportedException">No implementation exists for the provider.</exception>
    ILlmProvider Get(LlmProvider provider);
}
