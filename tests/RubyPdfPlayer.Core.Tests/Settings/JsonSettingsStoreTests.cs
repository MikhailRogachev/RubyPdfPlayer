using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Tests.Settings;

[TestFixture]
public class JsonSettingsStoreTests
{
    private string _tempDir = null!;
    private string _filePath = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        _filePath = Path.Combine(_tempDir, ".rubypdfplayer", "settings.json");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public void DefaultFilePath_IsInUserProfileFolder()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rubypdfplayer", "settings.json");

        Assert.That(JsonSettingsStore.DefaultFilePath, Is.EqualTo(expected));
    }

    [Test]
    public void Load_MissingFile_CreatesFolderAndFileWithDefaults()
    {
        var settings = new JsonSettingsStore(_filePath).Load();

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(_filePath), Is.True);
            Assert.That(settings.DefaultModel, Is.EqualTo("claude-opus-5-5"));
            Assert.That(settings.Models.Select(m => m.DisplayName),
                Is.EqualTo(new[] { "Claude Opus 5.5", "Gemini 4 Hydrogen" }));
            Assert.That(settings.Credentials.Keys,
                Is.EquivalentTo(new[] { LlmProvider.Anthropic, LlmProvider.Google }));
        });
    }

    [Test]
    public void Load_MissingFile_WritesReadableJson()
    {
        new JsonSettingsStore(_filePath).Load();
        var json = File.ReadAllText(_filePath);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"defaultModel\": \"claude-opus-5-5\""));
            Assert.That(json, Does.Contain("\"provider\": \"Anthropic\""));
            Assert.That(json, Does.Contain("\"Google\": {"));
            Assert.That(json, Does.Contain("\"apiKey\": \"\""));
        });
    }

    [Test]
    public void SaveThenLoad_RoundTripsEverything()
    {
        var store = new JsonSettingsStore(_filePath);
        var saved = AppSettings.CreateDefault();
        saved.Models[1] = saved.Models[1] with { Id = "gemini-test-id" };
        saved.Credentials[LlmProvider.Anthropic].ApiKey = "anthropic-key";
        saved.Credentials[LlmProvider.Google].ApiKey = "google-key";

        store.Save(saved);
        var loaded = store.Load();

        Assert.Multiple(() =>
        {
            Assert.That(loaded.DefaultModel, Is.EqualTo(saved.DefaultModel));
            Assert.That(loaded.Models, Is.EqualTo(saved.Models));
            Assert.That(loaded.Credentials[LlmProvider.Anthropic].ApiKey, Is.EqualTo("anthropic-key"));
            Assert.That(loaded.Credentials[LlmProvider.Google].ApiKey, Is.EqualTo("google-key"));
        });
    }

    [Test]
    public void Load_ExistingFile_IsNotOverwritten()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        const string json = """
            {
              // the user's own file
              "defaultModel": "my-model",
              "models": [ { "id": "my-model", "displayName": "Mine", "provider": "Google" } ],
              "credentials": { "Google": { "apiKey": "k" } },
            }
            """;
        File.WriteAllText(_filePath, json);

        var settings = new JsonSettingsStore(_filePath).Load();

        Assert.Multiple(() =>
        {
            Assert.That(settings.DefaultModel, Is.EqualTo("my-model"));
            Assert.That(settings.Models, Has.Count.EqualTo(1));
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(json));
        });
    }

    [Test]
    public void Load_MissingSections_BecomeEmpty()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, """{ "models": null, "credentials": null }""");

        var settings = new JsonSettingsStore(_filePath).Load();

        Assert.Multiple(() =>
        {
            Assert.That(settings.DefaultModel, Is.Empty);
            Assert.That(settings.Models, Is.Empty);
            Assert.That(settings.Credentials, Is.Empty);
        });
    }

    [TestCase("{ not json")]
    [TestCase("""{ "credentials": { "OpenAI": { "apiKey": "k" } } }""")]
    [TestCase("""{ "models": [ { "id": "x", "displayName": "X", "provider": "Unknown" } ] }""")]
    public void Load_InvalidFile_ThrowsSettingsExceptionAndKeepsFile(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, content);

        var ex = Assert.Throws<SettingsException>(() => new JsonSettingsStore(_filePath).Load());

        Assert.Multiple(() =>
        {
            Assert.That(ex!.FilePath, Is.EqualTo(_filePath));
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(content));
        });
    }

    [Test]
    public void Load_ModelWithoutMaxOutputTokens_UsesDefault()
    {
        WriteModel("""{ "id": "x", "displayName": "X", "provider": "Google" }""");

        Assert.That(new JsonSettingsStore(_filePath).Load().Models[0].MaxOutputTokens, Is.EqualTo(32_000));
    }

    [Test]
    public void Load_ModelWithMaxOutputTokens_UsesIt()
    {
        WriteModel("""{ "id": "x", "displayName": "X", "provider": "Google", "maxOutputTokens": 50000 }""");

        Assert.That(new JsonSettingsStore(_filePath).Load().Models[0].MaxOutputTokens, Is.EqualTo(50_000));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Load_MaxOutputTokensNotPositive_ThrowsSettingsException(int value)
    {
        WriteModel($$"""{ "id": "x", "displayName": "X", "provider": "Google", "maxOutputTokens": {{value}} }""");

        var ex = Assert.Throws<SettingsException>(() => new JsonSettingsStore(_filePath).Load());

        Assert.That(ex!.Message, Does.Contain("maxOutputTokens of X"));
    }

    [Test]
    public void Save_WritesMaxOutputTokensButNoComputedFields()
    {
        new JsonSettingsStore(_filePath).Save(AppSettings.CreateDefault());
        var json = File.ReadAllText(_filePath);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"maxOutputTokens\": 32000"));
            Assert.That(json, Does.Not.Contain("hasApiKey"));
        });
    }

    [Test]
    public void Load_FileWithoutSpeechSection_HasEmptySpeechKey()
    {
        WriteModel("""{ "id": "x", "displayName": "X", "provider": "Google" }""");

        Assert.That(new JsonSettingsStore(_filePath).Load().Speech.HasApiKey, Is.False);
    }

    [Test]
    public void SaveThenLoad_KeepsSpeechKeyApartFromGeminiKey()
    {
        var store = new JsonSettingsStore(_filePath);
        var saved = AppSettings.CreateDefault();
        saved.Speech.ApiKey = "speech-key";
        saved.Credentials[LlmProvider.Google].ApiKey = "gemini-key";

        store.Save(saved);
        var loaded = store.Load();

        Assert.That(loaded.Speech.ApiKey, Is.EqualTo("speech-key"));
        Assert.That(loaded.Credentials[LlmProvider.Google].ApiKey, Is.EqualTo("gemini-key"));
    }

    private void WriteModel(string model)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, $$"""{ "models": [ {{model}} ] }""");
    }

    [Test]
    public void Load_JsonNull_ThrowsSettingsException()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, "null");

        Assert.Throws<SettingsException>(() => new JsonSettingsStore(_filePath).Load());
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Constructor_EmptyPath_Throws(string path)
    {
        Assert.Throws<ArgumentException>(() => _ = new JsonSettingsStore(path));
    }

    [Test]
    public void Save_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new JsonSettingsStore(_filePath).Save(null!));
    }
}
