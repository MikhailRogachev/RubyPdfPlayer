namespace RubyPdfPlayer.UI.Services;

/// <summary>Dialogs for view models, so that view models don't depend on WPF and can be tested.</summary>
public interface IDialogService
{
    /// <summary>Lets the user choose a PDF file. Returns its path, or <c>null</c> when the user cancels.</summary>
    string? ChoosePdf();

    /// <summary>Asks a yes/no question.</summary>
    bool Confirm(string title, string question);

    /// <summary>Lets the user change a short text. Returns <c>null</c> when the user cancels.</summary>
    string? AskText(string title, string label, string text);
}
