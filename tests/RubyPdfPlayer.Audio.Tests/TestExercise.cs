using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Tests;

internal static class TestExercise
{
    /// <summary>A narrator with one sentence, S1 with two and S2 with one.</summary>
    public static ExerciseDocument Create() => new()
    {
        SourcePdf = "Lektion5.pdf",
        Language = ExerciseLanguage.De,
        Speakers =
        [
            new(Speaker.NarratorId, "Narrator", Gender.Unknown),
            new("S1", "Speaker 1", Gender.Unknown),
            new("S2", "Speaker 2", Gender.Unknown),
        ],
        Segments =
        [
            new("N", "Im Café"),
            new("S1", "Guten Tag. Wie geht es dir?"),
            new("S2", "Sehr gut!"),
        ],
    };
}
