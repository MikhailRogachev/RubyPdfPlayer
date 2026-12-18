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
                new LlmModel("gemini-4-hydrogen", "Gemini 4 Hydrogen", LlmProvider.Google),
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
        settings.Models[1] = settings.Models[1] with { Id = string.Empty };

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
        settings.Models[1] = settings.Models[1] with { Id = string.Empty };

        Assert.That(settings.AvailableModels.Select(m => m.Id), Is.EqualTo(new[] { "claude-opus-5-5" }));
    }

    [Test]
    public void CopyFrom_TakesOverEverything()
    {
        var settings = AppSettings.CreateDefault();
        var changed = AppSettings.CreateDefault();
        changed.DefaultModel = "gemini-4-hydrogen";
        changed.Models.RemoveAt(0);
        changed.Credentials[LlmProvider.Google].ApiKey = "gemini";
        changed.Speech.ApiKey = "speech";
        changed.Theme = AppTheme.Dark;

        settings.CopyFrom(changed);

        Assert.Multiple(() =>
        {
            Assert.That(settings.DefaultModel, Is.EqualTo("gemini-4-hydrogen"));
            Assert.That(settings.AvailableModels.Count(), Is.EqualTo(1));
            Assert.That(settings.Speech.ApiKey, Is.EqualTo("speech"));
            Assert.That(settings.Theme, Is.EqualTo(AppTheme.Dark));
        });
    }

    [Test]
    public void ProviderCredentials_ToString_HidesKey()
    {
        var credentials = new ProviderCredentials { ApiKey = "secret-value" };

        Assert.That(credentials.ToString(), Does.Not.Contain("secret-value"));
    }
}
