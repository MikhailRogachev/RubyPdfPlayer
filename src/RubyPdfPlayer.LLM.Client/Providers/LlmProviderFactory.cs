using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>Returns the Anthropic or Google provider.</summary>
public sealed class LlmProviderFactory : ILlmProviderFactory
{
    private readonly Dictionary<LlmProvider, ILlmProvider> _providers;

    public LlmProviderFactory()
        : this(new AnthropicLlmProvider(), new GeminiLlmProvider())
    {
    }

    public LlmProviderFactory(params ILlmProvider[] providers)
    {
        _providers = providers.ToDictionary(p => p.Provider);
    }

    public ILlmProvider Get(LlmProvider provider) =>
        _providers.TryGetValue(provider, out var implementation)
            ? implementation
            : throw new NotSupportedException($"No LLM client exists for the provider {provider}.");
}
