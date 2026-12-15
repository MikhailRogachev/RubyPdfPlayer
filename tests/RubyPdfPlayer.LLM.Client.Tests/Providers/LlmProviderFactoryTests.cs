using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Providers;

namespace RubyPdfPlayer.LLM.Client.Tests.Providers;

[TestFixture]
public class LlmProviderFactoryTests
{
    [Test]
    public void Default_ReturnsAnthropicAndGeminiProviders()
    {
        var factory = new LlmProviderFactory();

        Assert.Multiple(() =>
        {
            Assert.That(factory.Get(LlmProvider.Anthropic), Is.InstanceOf<AnthropicLlmProvider>());
            Assert.That(factory.Get(LlmProvider.Google), Is.InstanceOf<GeminiLlmProvider>());
        });
    }

    [Test]
    public void EveryProviderInSettings_HasAnImplementation()
    {
        var factory = new LlmProviderFactory();

        foreach (var provider in Enum.GetValues<LlmProvider>())
        {
            Assert.That(factory.Get(provider).Provider, Is.EqualTo(provider));
        }
    }

    [Test]
    public void MissingProvider_ThrowsNotSupported()
    {
        var factory = new LlmProviderFactory(new AnthropicLlmProvider());

        Assert.Throws<NotSupportedException>(() => factory.Get(LlmProvider.Google));
    }
}
