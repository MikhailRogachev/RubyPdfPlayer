using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Tests.Recognition;

[TestFixture]
public class LlmExerciseResponseTests
{
    private const string ValidDialogue = """
        {
          "language": "de",
          "speakers": [
            { "id": "S1", "name": "Anna", "gender": "female" },
            { "id": "S2", "name": "Herr Weber", "gender": "male" },
            { "id": "N", "name": "Narrator", "gender": "unknown" }
          ],
          "segments": [
            { "speaker": "N", "text": "Im Café." },
            { "speaker": "S1", "text": "Guten Tag." },
            { "speaker": "S2", "text": "Gern. Mit Milch?" }
          ]
        }
        """;

    [Test]
    public void Parse_ValidDialogue_ReadsEverything()
    {
        var response = LlmExerciseResponse.Parse(ValidDialogue);

        Assert.Multiple(() =>
        {
            Assert.That(response.Language, Is.EqualTo("de"));
            Assert.That(response.Speakers, Has.Count.EqualTo(3));
            Assert.That(response.Speakers[0], Is.EqualTo(new Speaker("S1", "Anna", Gender.Female)));
            Assert.That(response.Speakers[1].Gender, Is.EqualTo(Gender.Male));
            Assert.That(response.Segments[2], Is.EqualTo(new Segment("S2", "Gern. Mit Milch?")));
        });
    }

    [Test]
    public void Parse_PlainTextWithOnlyNarrator_IsValid()
    {
        const string json = """
            { "language": "ru", "speakers": [ { "id": "N", "name": "Narrator", "gender": "unknown" } ],
              "segments": [ { "speaker": "N", "text": "Москва — столица России." } ] }
            """;

        Assert.That(LlmExerciseResponse.Parse(json).Segments, Has.Count.EqualTo(1));
    }

    [TestCase(" EN ", "en")]
    [TestCase("Ru", "ru")]
    public void Parse_LanguageIsNormalized(string language, string expected)
    {
        var json = ValidDialogue.Replace("\"language\": \"de\"", $"\"language\": \"{language}\"");

        Assert.That(LlmExerciseResponse.Parse(json).Language, Is.EqualTo(expected));
    }

    [Test]
    public void Parse_OtherLanguage_IsAcceptedWithoutText()
    {
        var response = LlmExerciseResponse.Parse("""{ "language": "other", "speakers": [], "segments": [] }""");

        Assert.That(response.Language, Is.EqualTo(LlmExerciseResponse.OtherLanguage));
    }

    [TestCase(null, "empty")]
    [TestCase("", "empty")]
    [TestCase("   ", "empty")]
    [TestCase("null", "empty")]
    [TestCase("{ not json", "not valid JSON")]
    [TestCase("""{ "language": "fr", "speakers": [], "segments": [] }""", "unknown language")]
    [TestCase("""{ "language": "de", "speakers": [ { "id": "S1", "name": "A", "gender": "female" } ], "segments": [] }""", "no text")]
    [TestCase("""{ "language": "de", "speakers": [], "segments": [ { "speaker": "S9", "text": "Hallo" } ] }""", "unknown speaker \"S9\"")]
    [TestCase("""{ "language": "de", "speakers": [ { "id": "S1", "name": "A", "gender": "female" }, { "id": "S1", "name": "B", "gender": "male" } ], "segments": [ { "speaker": "S1", "text": "x" } ] }""", "\"S1\" twice")]
    [TestCase("""{ "language": "de", "speakers": [ { "id": "S1", "name": "A", "gender": "diverse" } ], "segments": [ { "speaker": "S1", "text": "x" } ] }""", "not valid JSON")]
    [TestCase("""{ "language": "de", "speakers": [ { "id": "", "name": "A", "gender": "female" } ], "segments": [ { "speaker": "", "text": "x" } ] }""", "without an id")]
    public void Parse_Invalid_ThrowsInvalidDataWithReason(string? json, string expectedReason)
    {
        var ex = Assert.Throws<InvalidDataException>(() => LlmExerciseResponse.Parse(json));

        Assert.That(ex!.Message, Does.Contain(expectedReason));
    }

    [TestCase("de", ExerciseLanguage.De)]
    [TestCase("en", ExerciseLanguage.En)]
    [TestCase("ru", ExerciseLanguage.Ru)]
    public void TryGetLanguage_KnownCodes(string code, ExerciseLanguage expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(LlmExerciseResponse.TryGetLanguage(code, out var language), Is.True);
            Assert.That(language, Is.EqualTo(expected));
        });
    }

    [TestCase("other")]
    [TestCase("fr")]
    [TestCase("")]
    public void TryGetLanguage_OtherCodes_IsFalse(string code)
    {
        Assert.That(LlmExerciseResponse.TryGetLanguage(code, out _), Is.False);
    }
}
