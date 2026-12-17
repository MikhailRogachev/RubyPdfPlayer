using CommunityToolkit.Mvvm.ComponentModel;
using RubyPdfPlayer.Audio.Sentences;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>One piece of the recognized text. <see cref="Speaker"/> is empty for the narrator.</summary>
public sealed record TextLine(string Speaker, string Text)
{
    /// <summary>The same text, split into the sentences the user can click.</summary>
    public IReadOnlyList<TextSentence> Sentences { get; init; } = [];

    // The sentences only repeat the text, so two lines with the same text are equal.
    public bool Equals(TextLine? other) => other is not null && Speaker == other.Speaker && Text == other.Text;

    public override int GetHashCode() => HashCode.Combine(Speaker, Text);
}

/// <summary>One sentence in the text.</summary>
/// <param name="sentence">The sentence to play, or <c>null</c> for a text without words.</param>
public sealed partial class TextSentence(ExerciseSentence? sentence, string text) : ObservableObject
{
    public ExerciseSentence? Sentence { get; } = sentence;

    public string Text { get; } = text;

    /// <summary>Whether it is played or was clicked last: it is highlighted.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}
