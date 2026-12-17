using System.Windows;

namespace RubyPdfPlayer.UI;

/// <summary>Asks for a short text.</summary>
public partial class TextInputWindow : Window
{
    public TextInputWindow(string title, string label, string text)
    {
        InitializeComponent();
        Title = title;
        InputLabel.Content = label;
        InputBox.Text = text;
        InputBox.SelectAll();
    }

    public string Text => InputBox.Text;

    private void OnSave(object sender, RoutedEventArgs e) => DialogResult = true;
}
