using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Tests.Settings;

[TestFixture]
public class AppSettingsTests
{
    [Test]
    public void CreateDefault_HasTwoModelsAndEmptyKeys()
    {
        var settings = AppSettings.CreateDefault();

        Assert.Multiple(() =>
        {
            Assert.That(settings.DefaultModel, Is.EqualTo("claude-opus-5-5"));
            Assert.That(settings.Models, Is.EqualTo(new[]
            {
                new LlmModel("claude-opus-5-5", "Claude Opus 5.5", LlmProvider.Anthropic),
                new LlmModel(string.Empty, "Gemini 4 Hydrogen", LlmProvider.Google),
            }));
            Assert.That(settings.Credentials.Values.Select(c => c.HasApiKey), Is.All.False);
        });
    }

    [Test]
    public void CreateDefault_ReturnsNewInstanceEachTime()
    {
        var first = AppSettings.CreateDefault();
        first.Credentials[LlmProvider.Anthropic].ApiKey = "changed";

        Assert.That(AppSettings.CreateDefault().Credentials[LlmProvider.Anthropic].HasApiKey, Is.False);
    }

    [Test]
    public void IsAvailable_WithIdAndKey_IsTrue()
    {
        var settings = AppSettings.CreateDefault();
        settings.Credentials[LlmProvider.Anthropic].ApiKey = "key";

        Assert.That(settings.IsAvailable(settings.Models[0]), Is.True);
    }

    [Test]
    public void IsAvailable_WithoutKey_IsFalse()
    {
        var settings = AppSettings.CreateDefault();

        Assert.That(settings.IsAvailable(settings.Models[0]), Is.False);
    }

    [Test]
    public void IsAvailable_WithoutModelId_IsFalse()
    {
        var settings = AppSettings.CreateDefault();
        settings.Credentials[LlmProvider.Google].ApiKey = "key";

        Assert.That(settings.IsAvailable(settings.Models[1]), Is.False);
    }

    [Test]
    public void IsAvailable_ProviderMissingFromCredentials_IsFalse()
    {
        var settings = AppSettings.CreateDefault();
        settings.Credentials.Remove(LlmProvider.Anthropic);

        Assert.That(settings.IsAvailable(settings.Models[0]), Is.False);
    }

    [Test]
    public void AvailableModels_ListsOnlyUsableModels()
    {
        var settings = AppSettings.CreateDefault();
        settings.Credentials[LlmProvider.Anthropic].ApiKey = "key";
        settings.Credentials[LlmProvider.Google].ApiKey = "key";

        Assert.That(settings.AvailableModels.Select(m => m.Id), Is.EqualTo(new[] { "claude-opus-5-5" }));
    }

    [Test]
    public void ProviderCredentials_ToString_HidesKey()
    {
        var credentials = new ProviderCredentials { ApiKey = "secret-value" };

        Assert.That(credentials.ToString(), Does.Not.Contain("secret-value"));
    }
}
