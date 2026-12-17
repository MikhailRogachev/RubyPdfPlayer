namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>One piece of the recognized text. <see cref="Speaker"/> is empty for the narrator.</summary>
public sealed record TextLine(string Speaker, string Text);
