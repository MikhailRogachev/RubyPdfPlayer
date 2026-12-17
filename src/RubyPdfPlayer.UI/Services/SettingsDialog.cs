using System.Windows;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI.Services;

/// <param name="createViewModel">Creates a new view model with the settings as they are in the file now.</param>
public sealed class SettingsDialog(Func<SettingsViewModel> createViewModel) : ISettingsDialog
{
    public bool Show() =>
        new SettingsWindow(createViewModel()) { Owner = Application.Current.MainWindow }.ShowDialog() == true;
}
