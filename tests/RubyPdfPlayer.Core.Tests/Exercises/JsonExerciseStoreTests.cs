using System.Text.Json;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Tests.Exercises;

[TestFixture]
public class JsonExerciseStoreTests
{
    private string _folder = null!;
    private JsonExerciseStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"), "exercises");
        _store = new JsonExerciseStore(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        var root = Path.GetDirectoryName(_folder)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void DefaultFolder_IsExercisesInUserProfile()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rubypdfplayer", "exercises");

        Assert.Multiple(() =>
        {
            Assert.That(AppFolders.ExercisesFolder, Is.EqualTo(expected));
            Assert.That(new JsonExerciseStore().Folder, Is.EqualTo(expected));
        });
    }

    [TestCase(@"C:\pdfs\Lektion5.pdf", "Lektion5.de.json")]
    [TestCase("Lektion 5 Hören.pdf", "Lektion 5 Hören.de.json")]
    [TestCase(@"D:\Уроки\Урок 3.PDF", "Урок 3.de.json")]
    [TestCase("no-extension", "no-extension.de.json")]
    public void GetPath_UsesPdfFileNameInFolder(string pdfPath, string expectedName)
    {
        Assert.That(_store.GetPath(pdfPath, ExerciseLanguage.De), Is.EqualTo(Path.Combine(_folder, expectedName)));
    }

    [Test]
    public void Title_IsSavedAndListed_AndLeftOutWithoutOne()
    {
        var exercise = new ExerciseDocument { SourcePdf = "Lektion5.pdf", Segments = [new Segment("S1", "Ja.")] };
        var path = _store.Save(exercise);
        Assert.That(File.ReadAllText(path), Does.Not.Contain("title"));

        exercise.Title = "Im Café";
        _store.Update(path, exercise);

        Assert.That(_store.List().Exercises.Select(info => (info.Title, info.JsonPath)), Is.EqualTo(new[] { ("Im Café", path) }));
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(@"C:\pdfs\")]
    public void GetPath_NoFileName_Throws(string pdfPath)
    {
        Assert.Throws<ArgumentException>(() => _store.GetPath(pdfPath, ExerciseLanguage.De));
    }

    [Test]
    public void Save_CreatesFolderAndReturnsPath()
    {
        var path = _store.Save(CreateExercise());

        Assert.Multiple(() =>
        {
            Assert.That(path, Is.EqualTo(Path.Combine(_folder, "Lektion5.de.json")));
            Assert.That(File.Exists(path), Is.True);
            Assert.That(_store.Exists(@"C:\anywhere\Lektion5.pdf", ExerciseLanguage.De), Is.True);
            Assert.That(File.Exists(path + ".tmp"), Is.False);
        });
    }

    [Test]
    public void Save_WritesConfirmedFormat()
    {
        var json = File.ReadAllText(_store.Save(CreateExercise()));

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"sourcePdf\": \"Lektion5.pdf\""));
            Assert.That(json, Does.Contain("\"model\": \"claude-opus-5-5\""));
            Assert.That(json, Does.Contain("\"createdAt\": \"2026-12-15T10:00:00+00:00\""));
            Assert.That(json, Does.Contain("\"language\": \"de\""));
            Assert.That(json, Does.Contain("\"gender\": \"female\""));
            Assert.That(json, Does.Contain("\"speaker\": \"S1\""));
            Assert.That(json, Does.Contain("Guten Tag, ich hätte gern einen Kaffee."), "umlauts are not escaped");
        });
    }

    [Test]
    public void Save_WritesOnlyTheFieldsOfTheFormat()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(_store.Save(CreateExercise())));

        Assert.Multiple(() =>
        {
            Assert.That(FieldNames(json.RootElement),
                Is.EqualTo(new[] { "sourcePdf", "model", "createdAt", "language", "speakers", "segments" }));
            Assert.That(FieldNames(json.RootElement.GetProperty("speakers")[0]), Is.EqualTo(new[] { "id", "name", "gender" }));
            Assert.That(FieldNames(json.RootElement.GetProperty("segments")[0]), Is.EqualTo(new[] { "speaker", "text" }));
        });
    }

    [Test]
    public void Load_OldFileWithExtraFields_IsRead()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "old.json");
        File.WriteAllText(path, """
            {
              "sourcePdf": "old.pdf", "language": "de",
              "speakers": [ { "id": "N", "name": "Narrator", "gender": "unknown", "isNarrator": true } ],
              "segments": [ { "speaker": "N", "text": "Im Café." } ],
              "fullText": "Im Café.", "personCount": 0
            }
            """);

        Assert.That(_store.Load(path).FullText, Is.EqualTo("Im Café."));
    }

    [Test]
    public void SaveThenLoad_RoundTrips()
    {
        var saved = CreateExercise();

        var loaded = _store.Load(_store.Save(saved));

        Assert.Multiple(() =>
        {
            Assert.That(loaded.SourcePdf, Is.EqualTo(saved.SourcePdf));
            Assert.That(loaded.Model, Is.EqualTo(saved.Model));
            Assert.That(loaded.CreatedAt, Is.EqualTo(saved.CreatedAt));
            Assert.That(loaded.Language, Is.EqualTo(ExerciseLanguage.De));
            Assert.That(loaded.Speakers, Is.EqualTo(saved.Speakers));
            Assert.That(loaded.Segments, Is.EqualTo(saved.Segments));
        });
    }

    [Test]
    public void Save_ExistingFile_IsReplaced()
    {
        _store.Save(CreateExercise());
        var second = CreateExercise();
        second.Model = "other-model";

        var loaded = _store.Load(_store.Save(second));

        Assert.That(loaded.Model, Is.EqualTo("other-model"));
    }

    [Test]
    public void Save_RussianText_RoundTrips()
    {
        var exercise = CreateExercise();
        exercise.Language = ExerciseLanguage.Ru;
        exercise.Segments = [new Segment("S1", "Здравствуйте! Как дела?")];

        var path = _store.Save(exercise);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(path), Does.Contain("Здравствуйте! Как дела?"));
            Assert.That(_store.Load(path).Language, Is.EqualTo(ExerciseLanguage.Ru));
        });
    }

    [Test]
    public void Save_TwoLanguagesOfOnePdf_KeepsBoth()
    {
        var german = _store.Save(CreateExercise());
        var exercise = CreateExercise();
        exercise.Language = ExerciseLanguage.Ru;

        var russian = _store.Save(exercise);

        Assert.Multiple(() =>
        {
            Assert.That(Path.GetFileName(russian), Is.EqualTo("Lektion5.ru.json"));
            Assert.That(_store.Load(german).Language, Is.EqualTo(ExerciseLanguage.De));
            Assert.That(_store.Load(russian).Language, Is.EqualTo(ExerciseLanguage.Ru));
            Assert.That(_store.Exists("Lektion5.pdf", ExerciseLanguage.En), Is.False);
        });
    }

    [Test]
    public void Exists_NoFile_IsFalse()
    {
        Assert.That(_store.Exists("Lektion5.pdf", ExerciseLanguage.De), Is.False);
    }

    [Test]
    public void List_NewestFirst_WithOneEntryPerLanguage()
    {
        _store.Save(CreateExercise());
        var russian = CreateExercise();
        russian.Language = ExerciseLanguage.Ru;
        russian.CreatedAt = russian.CreatedAt.AddDays(1);
        _store.Save(russian);

        var list = _store.List();

        Assert.Multiple(() =>
        {
            Assert.That(list.Exercises.Select(e => e.Language), Is.EqualTo(new[] { ExerciseLanguage.Ru, ExerciseLanguage.De }));
            Assert.That(list.Exercises.Select(e => e.SourcePdf), Is.All.EqualTo("Lektion5.pdf"));
            Assert.That(list.Exercises[0].JsonPath, Is.EqualTo(_store.GetPath("Lektion5.pdf", ExerciseLanguage.Ru)));
            Assert.That(list.UnreadableFiles, Is.Empty);
        });
    }

    [Test]
    public void List_SkipsOtherFilesAndReportsDamagedOnes()
    {
        _store.Save(CreateExercise());
        File.WriteAllText(Path.Combine(_folder, "Lektion5.de.audio.json"), "{}");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "x");
        File.WriteAllText(Path.Combine(_folder, "damaged.de.json"), "{ not json");
        File.WriteAllText(Path.Combine(_folder, "empty.de.json"), "{}");

        var list = _store.List();

        Assert.That(list.Exercises, Has.Count.EqualTo(1));
        Assert.That(list.UnreadableFiles.Select(Path.GetFileName), Is.EquivalentTo(new[] { "damaged.de.json", "empty.de.json" }));
    }

    [Test]
    public void List_NoFolderYet_IsEmpty()
    {
        Assert.That(_store.List().Exercises, Is.Empty);
        Assert.That(Directory.Exists(_folder), Is.False, "listing creates nothing");
    }

    [Test]
    public void Load_MissingFile_ThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => _store.Load(Path.Combine(_folder, "missing.json")));
    }

    [TestCase("{ not json")]
    [TestCase("""{ "language": "fr" }""")]
    [TestCase("""{ "speakers": [ { "id": "S1", "name": "A", "gender": "other" } ] }""")]
    [TestCase("null")]
    public void Load_InvalidFile_ThrowsInvalidData(string content)
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "bad.json");
        File.WriteAllText(path, content);

        Assert.Throws<InvalidDataException>(() => _store.Load(path));
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Constructor_EmptyFolder_Throws(string folder)
    {
        Assert.Throws<ArgumentException>(() => _ = new JsonExerciseStore(folder));
    }

    private static string[] FieldNames(JsonElement element) => [.. element.EnumerateObject().Select(p => p.Name)];

    private static ExerciseDocument CreateExercise() => new()
    {
        SourcePdf = "Lektion5.pdf",
        Model = "claude-opus-5-5",
        CreatedAt = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
        Language = ExerciseLanguage.De,
        Speakers =
        [
            new Speaker("S1", "Anna", Gender.Female),
            new Speaker("S2", "Herr Weber", Gender.Male),
            new Speaker(Speaker.NarratorId, "Narrator", Gender.Unknown),
        ],
        Segments =
        [
            new Segment("N", "Im Café."),
            new Segment("S1", "Guten Tag, ich hätte gern einen Kaffee."),
            new Segment("S2", "Gern. Mit Milch?"),
        ],
    };
}
