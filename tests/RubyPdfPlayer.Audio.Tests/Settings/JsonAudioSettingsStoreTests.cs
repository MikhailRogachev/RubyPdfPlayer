using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Tests.Settings;

[TestFixture]
public class JsonAudioSettingsStoreTests
{
    private string _folder = null!;
    private JsonAudioSettingsStore _store = null!;
    private ExerciseDocument _exercise = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _store = new JsonAudioSettingsStore(new JsonExerciseStore(_folder), NullLogger<JsonAudioSettingsStore>.Instance);
        _exercise = TestExercise.Create();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Load_NoFile_DefaultsWithSuggestedVoices()
    {
        var settings = _store.Load(_exercise);

        Assert.Multiple(() =>
        {
            Assert.That(settings.Speed, Is.EqualTo(1.0));
            Assert.That(settings.SecondsBetweenSentences, Is.EqualTo(3));
            Assert.That(settings.IncludeNarrator, Is.False);
            Assert.That(settings.Voices.Keys, Is.EquivalentTo(new[] { "N", "S1", "S2" }));
            Assert.That(Directory.EnumerateFiles(_folder), Is.Empty, "loading writes nothing");
        });
    }

    [Test]
    public void SaveThenLoad_RoundTripsNextToTheExercise()
    {
        var saved = _store.Load(_exercise);
        saved.Speed = 0.8;
        saved.SecondsBetweenSentences = 5;
        saved.IncludeNarrator = true;
        saved.Voices["S1"] = "Orus";

        Assert.That(_store.Save(_exercise, saved), Is.True);
        var loaded = _store.Load(_exercise);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.EnumerateFiles(_folder).Select(Path.GetFileName), Is.EqualTo(new[] { "Lektion5.de.audio.json" }));
            Assert.That(loaded.Speed, Is.EqualTo(0.8));
            Assert.That(loaded.SecondsBetweenSentences, Is.EqualTo(5));
            Assert.That(loaded.IncludeNarrator, Is.True);
            Assert.That(loaded.Voices, Is.EqualTo(saved.Voices));
        });
    }

    [Test]
    public void Load_ValuesOutOfRange_AreCorrected()
    {
        File.WriteAllText(_store.GetPath(_exercise), """{ "speed": 9, "secondsBetweenSentences": -1, "voices": null }""");

        var settings = _store.Load(_exercise);

        Assert.Multiple(() =>
        {
            Assert.That(settings.Speed, Is.EqualTo(1.5));
            Assert.That(settings.SecondsBetweenSentences, Is.Zero);
            Assert.That(settings.Voices, Has.Count.EqualTo(3));
        });
    }

    [TestCase("{ not json")]
    [TestCase("null")]
    public void Load_DamagedFile_UsesDefaults(string content)
    {
        File.WriteAllText(_store.GetPath(_exercise), content);

        Assert.That(_store.Load(_exercise).SecondsBetweenSentences, Is.EqualTo(3));
    }

    [Test]
    public void Load_SpeakersChanged_KeepsChoicesThatFit()
    {
        var saved = _store.Load(_exercise);
        saved.Voices["S2"] = "Umbriel";
        _store.Save(_exercise, saved);
        _exercise.Speakers = [new("S2", "Tom", Gender.Male), new("S3", "Eva", Gender.Female)];

        var voices = _store.Load(_exercise).Voices;

        Assert.That(voices["S2"], Is.EqualTo("Umbriel"));
        Assert.That(voices.Keys, Is.EquivalentTo(new[] { "S2", "S3" }));
    }

    [Test]
    public void Save_NotPossible_ReturnsFalse()
    {
        var blocked = Path.Combine(_folder, "blocked");
        File.WriteAllText(blocked, "a file where the folder should be");
        var store = new JsonAudioSettingsStore(new JsonExerciseStore(blocked), NullLogger<JsonAudioSettingsStore>.Instance);

        Assert.That(store.Save(_exercise, new AudioSettings()), Is.False);
    }
}
