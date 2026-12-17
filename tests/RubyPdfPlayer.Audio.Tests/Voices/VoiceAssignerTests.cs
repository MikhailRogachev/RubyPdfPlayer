using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Tests.Voices;

[TestFixture]
public class VoiceAssignerTests
{
    private static readonly Speaker Narrator = new(Speaker.NarratorId, "Narrator", Gender.Unknown);
    private static readonly Speaker First = new("S1", "Speaker 1", Gender.Unknown);
    private static readonly Speaker Second = new("S2", "Speaker 2", Gender.Unknown);

    [Test]
    public void Catalog_HasDifferentVoicesOfBothGenders()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VoiceCatalog.All.Select(v => v.Name), Is.Unique);
            Assert.That(VoiceCatalog.All.Count(v => v.Gender == Gender.Female), Is.EqualTo(14));
            Assert.That(VoiceCatalog.All.Count(v => v.Gender == Gender.Male), Is.EqualTo(16));
        });
    }

    [Test]
    public void Assign_UnknownGender_FemaleAndMaleInTurn()
    {
        var voices = VoiceAssigner.Assign([Narrator, First, Second]);

        Assert.Multiple(() =>
        {
            Assert.That(GenderOf(voices["S1"]), Is.EqualTo(Gender.Female));
            Assert.That(GenderOf(voices["S2"]), Is.EqualTo(Gender.Male));
            Assert.That(voices.Values, Is.Unique);
            Assert.That(voices, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public void Assign_KnownGender_GetsMatchingVoice()
    {
        var voices = VoiceAssigner.Assign([new("S1", "Herr Weber", Gender.Male), new("S2", "Tom", Gender.Male), new("S3", "Anna", Gender.Female)]);

        Assert.That(voices.Values.Select(GenderOf), Is.EqualTo(new[] { Gender.Male, Gender.Male, Gender.Female }));
        Assert.That(voices.Values, Is.Unique);
    }

    [Test]
    public void Assign_SameSpeakers_SameVoices()
    {
        Assert.That(VoiceAssigner.Assign([First, Second]), Is.EqualTo(VoiceAssigner.Assign([First, Second])));
    }

    [Test]
    public void Assign_NarratorDoesNotChangeTheVoicesOfPeople()
    {
        var with = VoiceAssigner.Assign([Narrator, First, Second]);
        var without = VoiceAssigner.Assign([First, Second]);

        Assert.That((with["S1"], with["S2"]), Is.EqualTo((without["S1"], without["S2"])));
    }

    [Test]
    public void Assign_KeepsValidChoicesAndReplacesOthers()
    {
        var chosen = new Dictionary<string, string> { ["S1"] = "Charon", ["S2"] = "Charon", ["S3"] = "Unknown", ["S9"] = "Kore" };

        var voices = VoiceAssigner.Assign([First, Second, new("S3", "Speaker 3", Gender.Unknown)], chosen);

        Assert.Multiple(() =>
        {
            Assert.That(voices["S1"], Is.EqualTo("Charon"));
            Assert.That(voices.Keys, Is.EquivalentTo(new[] { "S1", "S2", "S3" }));
            Assert.That(voices.Values, Is.Unique);
            Assert.That(voices.Values.All(VoiceCatalog.Contains), Is.True);
        });
    }

    [Test]
    public void Assign_MoreWomenThanFemaleVoices_StillDifferentVoices()
    {
        var speakers = Enumerable.Range(1, VoiceCatalog.All.Count).Select(i => new Speaker($"S{i}", "x", Gender.Female)).ToList();

        Assert.That(VoiceAssigner.Assign(speakers).Values, Is.Unique);
    }

    [Test]
    public void Assign_MoreSpeakersThanVoices_Throws()
    {
        var speakers = Enumerable.Range(0, VoiceCatalog.All.Count + 1).Select(i => new Speaker($"S{i}", "x", Gender.Male)).ToList();

        Assert.Throws<TooManySpeakersException>(() => VoiceAssigner.Assign(speakers));
    }

    [Test]
    public void Change_FreeVoice_ChangesOnlyThisSpeaker()
    {
        var voices = VoiceAssigner.Change(new Dictionary<string, string> { ["S1"] = "Kore", ["S2"] = "Puck" }, "S1", "Orus");

        Assert.That(voices, Is.EqualTo(new Dictionary<string, string> { ["S1"] = "Orus", ["S2"] = "Puck" }));
    }

    [Test]
    public void Change_VoiceOfAnotherSpeaker_Swaps()
    {
        var voices = VoiceAssigner.Change(new Dictionary<string, string> { ["S1"] = "Kore", ["S2"] = "Puck" }, "S1", "Puck");

        Assert.That(voices, Is.EqualTo(new Dictionary<string, string> { ["S1"] = "Puck", ["S2"] = "Kore" }));
    }

    [TestCase("S1", "Nobody")]
    [TestCase("S9", "Puck")]
    public void Change_UnknownVoiceOrSpeaker_Throws(string speakerId, string voice)
    {
        Assert.Throws<ArgumentException>(
            () => VoiceAssigner.Change(new Dictionary<string, string> { ["S1"] = "Kore" }, speakerId, voice));
    }

    private static Gender GenderOf(string voice) => VoiceCatalog.All.Single(v => v.Name == voice).Gender;
}
