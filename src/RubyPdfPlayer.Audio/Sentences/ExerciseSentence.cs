using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Sentences;

/// <summary>One sentence of an exercise.</summary>
/// <param name="Index">The position in the whole exercise, including the sentences of the narrator.</param>
/// <param name="SegmentIndex">The position of its segment in <see cref="ExerciseDocument.Segments"/>.</param>
/// <param name="SpeakerId">The <see cref="Speaker.Id"/> of the speaker.</param>
/// <param name="Text">The sentence itself.</param>
public sealed record ExerciseSentence(int Index, int SegmentIndex, string SpeakerId, string Text)
{
    public bool IsNarrator => SpeakerId == Speaker.NarratorId;
}
