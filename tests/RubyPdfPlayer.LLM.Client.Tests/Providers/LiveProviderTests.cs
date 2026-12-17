using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.LLM.Client.Recognition;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace RubyPdfPlayer.LLM.Client.Tests.Providers;

/// <summary>
/// Calls the real APIs and costs money, so these never run in a plain <c>dotnet test</c>:
/// they are [Explicit] and also need a key in an environment variable. Run them on purpose, e.g.:
/// <c>dotnet test --filter "TestCategory=Live"</c> with RUBYPDF_ANTHROPIC_API_KEY set
/// (and RUBYPDF_GEMINI_API_KEY plus RUBYPDF_GEMINI_MODEL_ID for Gemini).
/// </summary>
[TestFixture]
[Explicit("Calls the real LLM APIs and costs money.")]
[Category("Live")]
public class LiveProviderTests
{
    [Test]
    public async Task Anthropic_RecognizesGermanDialogue()
    {
        var key = RequireVariable("RUBYPDF_ANTHROPIC_API_KEY");

        await AssertRecognizesDialogue(new AnthropicLlmProvider(), "claude-opus-5-5", key);
    }

    [Test]
    public async Task Gemini_RecognizesGermanDialogue()
    {
        var key = RequireVariable("RUBYPDF_GEMINI_API_KEY");
        var modelId = RequireVariable("RUBYPDF_GEMINI_MODEL_ID");

        await AssertRecognizesDialogue(new GeminiLlmProvider(), modelId, key);
    }

    [Test]
    public async Task Anthropic_BilingualPdf_ReturnsOnlyGerman()
    {
        var key = RequireVariable("RUBYPDF_ANTHROPIC_API_KEY");
        var pdf = CreatePdf(
            "Anna: Guten Tag, ich moechte einen Kaffee, bitte.",
            "Anna: Good morning, I would like a coffee, please.",
            "Herr Weber: Gern. Mit Milch und Zucker?",
            "Mr Weber: Certainly. With milk and sugar?");
        var prompt = JsonPromptStoreDefault().Render(ExerciseLanguage.De);

        var response = await new AnthropicLlmProvider().RecognizeAsync(
            new LlmRequest("claude-opus-5-5", key, pdf, prompt.System, prompt.User));

        var text = string.Join(' ', LlmExerciseResponse.Parse(response.Json).Segments.Select(s => s.Text));
        Assert.That(text, Does.Contain("Guten Tag").And.Contain("Zucker").And.Not.Contain("coffee").And.Not.Contain("sugar"));
    }

    private static async Task AssertRecognizesDialogue(ILlmProvider provider, string modelId, string apiKey)
    {
        var prompt = new PromptTemplate
        {
            System = [.. JsonPromptStoreDefault().System],
            User = [.. JsonPromptStoreDefault().User],
        }.Render(ExerciseLanguage.De);

        var response = await provider.RecognizeAsync(
            new LlmRequest(modelId, apiKey, CreateDialoguePdf(), prompt.System, prompt.User));

        Assert.That(response.IsRefused, Is.False, response.RefusalReason);
        var answer = LlmExerciseResponse.Parse(response.Json);
        Assert.Multiple(() =>
        {
            Assert.That(answer.Language, Is.EqualTo("de"));
            Assert.That(answer.Speakers.Count(s => s.Id != "N"), Is.EqualTo(2));
            Assert.That(answer.Segments, Has.Count.GreaterThanOrEqualTo(2));
        });
    }

    private static PromptTemplate JsonPromptStoreDefault()
    {
        var path = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"), "prompt.json");
        try
        {
            return new JsonPromptStore(path).Load();
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    private static byte[] CreateDialoguePdf() => CreatePdf(
        "Im Cafe",
        "Anna: Guten Tag, ich moechte einen Kaffee, bitte.",
        "Herr Weber: Gern. Mit Milch und Zucker?",
        "Anna: Nur mit Milch, danke.");

    private static byte[] CreatePdf(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        for (var i = 0; i < lines.Length; i++)
        {
            page.AddText(lines[i], 12, new PdfPoint(50, 750 - (i * 20)), font);
        }

        return builder.Build();
    }

    private static string RequireVariable(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            Assert.Ignore($"Set {name} to run this test.");
        }

        return value!;
    }
}
