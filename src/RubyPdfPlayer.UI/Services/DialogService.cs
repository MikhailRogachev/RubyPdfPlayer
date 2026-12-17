using System.Windows;
using Microsoft.Win32;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Shows the standard Windows dialogs.</summary>
public sealed class DialogService : IDialogService
{
    public string? ChoosePdf()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a PDF file",
            Filter = "PDF files (*.pdf)|*.pdf",
            CheckFileExists = true,
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public bool Confirm(string title, string question) => MessageBox.Show(
        Application.Current.MainWindow!, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public string? AskText(string title, string label, string text)
    {
        var dialog = new TextInputWindow(title, label, text) { Owner = Application.Current.MainWindow };
        return dialog.ShowDialog() == true ? dialog.Text : null;
    }
}
