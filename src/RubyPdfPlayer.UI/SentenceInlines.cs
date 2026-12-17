using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI;

/// <summary>
/// Shows sentences as one flowing text in a <see cref="TextBlock"/>, where each sentence can be clicked.
/// Looks and the command come from the style "SentenceStyle".
/// </summary>
public static class SentenceInlines
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(IReadOnlyList<TextSentence>), typeof(SentenceInlines), new PropertyMetadata(null, OnSourceChanged));

    public static IReadOnlyList<TextSentence>? GetSource(DependencyObject element) =>
        (IReadOnlyList<TextSentence>?)element.GetValue(SourceProperty);

    public static void SetSource(DependencyObject element, IReadOnlyList<TextSentence>? value) =>
        element.SetValue(SourceProperty, value);

    private static void OnSourceChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var textBlock = (TextBlock)element;
        textBlock.Inlines.Clear();
        foreach (var sentence in (IReadOnlyList<TextSentence>?)e.NewValue ?? [])
        {
            if (textBlock.Inlines.Count > 0)
            {
                textBlock.Inlines.Add(new Run(" "));
            }

            if (sentence.Sentence is null)
            {
                textBlock.Inlines.Add(new Run(sentence.Text));
                continue;
            }

            var link = new Hyperlink(new Run(sentence.Text)) { DataContext = sentence };
            link.SetResourceReference(FrameworkContentElement.StyleProperty, "SentenceStyle");
            sentence.PropertyChanged += (_, args) =>
            {
                // The text scrolls with the audio.
                if (args.PropertyName == nameof(TextSentence.IsCurrent) && sentence.IsCurrent)
                {
                    link.BringIntoView();
                }
            };
            textBlock.Inlines.Add(link);
        }
    }
}
