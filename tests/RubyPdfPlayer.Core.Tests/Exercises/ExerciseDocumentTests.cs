using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Core.Tests.Exercises;

[TestFixture]
public class ExerciseDocumentTests
{
    [Test]
    public void PersonCount_DoesNotCountNarrator()
    {
        var exercise = new ExerciseDocument
        {
            Speakers =
            [
                new Speaker("S1", "Anna", Gender.Female),
                new Speaker("S2", "Tom", Gender.Male),
                new Speaker(Speaker.NarratorId, "Narrator", Gender.Unknown),
            ],
        };

        Assert.That(exercise.PersonCount, Is.EqualTo(2));
    }

    [Test]
    public void PersonCount_PlainTextWithOnlyNarrator_IsZero()
    {
        var exercise = new ExerciseDocument { Speakers = [new Speaker("N", "Narrator", Gender.Unknown)] };

        Assert.That(exercise.PersonCount, Is.Zero);
    }

    [Test]
    public void FullText_JoinsAllSegments()
    {
        var exercise = new ExerciseDocument
        {
            Segments = [new Segment("N", "Im Café."), new Segment("S1", "Hallo!")],
        };

        Assert.That(exercise.FullText, Is.EqualTo("Im Café.Hallo!"));
    }
}
