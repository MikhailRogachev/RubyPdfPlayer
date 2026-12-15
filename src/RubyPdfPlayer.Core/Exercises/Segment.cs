namespace RubyPdfPlayer.Core.Exercises;

/// <summary>One piece of text spoken by one speaker, in reading order.</summary>
/// <param name="Speaker">The <see cref="Exercises.Speaker.Id"/> of the speaker.</param>
/// <param name="Text">The text, without a speaker label such as "Anna:".</param>
public sealed record Segment(string Speaker, string Text);
