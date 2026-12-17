using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Prompts;

namespace RubyPdfPlayer.LLM.Client.Tests.Prompts;

[TestFixture]
public class JsonPromptStoreTests
{
    private string _tempDir = null!;
    private string _filePath = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        _filePath = Path.Combine(_tempDir, ".rubypdfplayer", "prompt.json");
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
    public void DefaultFilePath_IsPromptJsonInUserProfile()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rubypdfplayer", "prompt.json");

        Assert.That(new JsonPromptStore().FilePath, Is.EqualTo(expected));
    }

    [Test]
    public void Load_MissingFile_CreatesItWithDefaultPrompt()
    {
        var prompt = new JsonPromptStore(_filePath).Load();

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(JsonPromptStore.DefaultPromptJson));
            Assert.That(prompt.System, Is.Not.Empty);
            Assert.That(prompt.User, Is.Not.Empty);
        });
    }

    [TestCase(ExerciseLanguage.De, "only the German text", "\"de\"")]
    [TestCase(ExerciseLanguage.En, "only the English text", "\"en\"")]
    [TestCase(ExerciseLanguage.Ru, "only the Russian text", "\"ru\"")]
    public void DefaultPrompt_StatesLimitsAndLanguage(ExerciseLanguage language, string expectedRule, string expectedCode)
    {
        var rendered = new JsonPromptStore(_filePath).Load().Render(language);

        Assert.Multiple(() =>
        {
            Assert.That(rendered.System, Does.Contain($"at most {InputLimits.MaxPages} pages"));
            Assert.That(rendered.System, Does.Contain($"at most {InputLimits.MaxCharacters} characters"));
            Assert.That(rendered.System, Does.Not.Contain("{MaxPages}"));
            Assert.That(rendered.System, Does.Not.Contain("{MaxCharacters}"));
            Assert.That(rendered.System, Does.Contain(expectedRule).And.Contain(expectedCode).And.Contain("\"other\""));
            Assert.That(rendered.System + rendered.User, Does.Not.Contain("{Language"));
            Assert.That(rendered.System, Does.Contain("Never shorten"));
        });
    }

    [Test]
    public void Load_ExistingFile_IsUsedAndNotOverwritten()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        const string json = """
            {
              // edited by the user
              "system": ["Max {MaxPages} pages.", "Max {MaxCharacters} characters."],
              "user": ["Go: {Language}."],
            }
            """;
        File.WriteAllText(_filePath, json);

        var rendered = new JsonPromptStore(_filePath).Load().Render(ExerciseLanguage.De);

        Assert.Multiple(() =>
        {
            Assert.That(rendered.System, Is.EqualTo($"Max {InputLimits.MaxPages} pages.\nMax {InputLimits.MaxCharacters} characters."));
            Assert.That(rendered.User, Is.EqualTo("Go: German."));
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(json));
        });
    }

    [Test]
    public void Render_PromptWithoutLanguage_GetsItAdded()
    {
        var rendered = new PromptTemplate { System = ["Recognize."], User = ["Go."] }.Render(ExerciseLanguage.Ru);

        Assert.That(rendered.User, Does.StartWith("Go.\n").And.Contain("only the Russian text"));
    }

    [Test]
    public void Load_FileCannotBeCreated_ThrowsPromptException()
    {
        // A file where the folder should be makes the folder impossible to create.
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.GetDirectoryName(_filePath)!, "not a folder");

        var ex = Assert.Throws<PromptException>(() => new JsonPromptStore(_filePath).Load());

        Assert.That(ex!.Message, Does.Contain("can't be created"));
    }

    [TestCase("{ not json")]
    [TestCase("""{ "system": "a plain string", "user": ["x"] }""")]
    [TestCase("""{ "system": [], "user": ["x"] }""")]
    [TestCase("""{ "system": ["x"] }""")]
    [TestCase("null")]
    public void Load_InvalidFile_ThrowsPromptExceptionAndKeepsFile(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, content);

        var ex = Assert.Throws<PromptException>(() => new JsonPromptStore(_filePath).Load());

        Assert.Multiple(() =>
        {
            Assert.That(ex!.FilePath, Is.EqualTo(_filePath));
            Assert.That(File.ReadAllText(_filePath), Is.EqualTo(content));
        });
    }
}
