namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>The provider's API failed: network, authentication, rate limit, server error, or a cut-off answer.</summary>
public sealed class LlmApiException(string message, Exception? innerException = null)
    : Exception(message, innerException);
