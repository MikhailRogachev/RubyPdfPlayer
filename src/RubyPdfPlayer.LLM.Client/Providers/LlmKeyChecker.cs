using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>Checks the API keys of the models, for the settings window.</summary>
public interface ILlmKeyChecker
{
    /// <summary>Asks the provider of the model whether the key and the model ID work. Generates nothing. Never logs the key.</summary>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    Task<KeyCheckResult> CheckAsync(LlmModel model, string apiKey, CancellationToken cancellationToken = default);
}

public sealed class LlmKeyChecker(
    ILlmProviderFactory providerFactory, TimeProvider timeProvider, ILogger<LlmKeyChecker> logger) : ILlmKeyChecker
{
    public async Task<KeyCheckResult> CheckAsync(LlmModel model, string apiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new KeyCheckResult(false, "Enter a key first.");
        }

        if (string.IsNullOrWhiteSpace(model.Id))
        {
            return new KeyCheckResult(false, "Enter the model ID first.");
        }

        using var timeout = new CancellationTokenSource(KeyCheckResult.Timeout, timeProvider);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            await providerFactory.Get(model.Provider).CheckAsync(model.Id, apiKey, stop.Token);
            return KeyCheckResult.Success;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Checking the key of {Provider} took too long", model.Provider);
            return new KeyCheckResult(false, $"{model.Provider} took too long to answer. Try again later.");
        }
        catch (LlmApiException ex)
        {
            logger.LogWarning(ex, "The key check of {Provider} failed", model.Provider);
            return new KeyCheckResult(false, ex.Message);
        }
    }
}
