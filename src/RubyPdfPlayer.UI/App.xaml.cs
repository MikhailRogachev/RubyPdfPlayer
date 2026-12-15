using System.Windows;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private readonly ISettingsStore _settingsStore = new JsonSettingsStore();

    /// <summary>The settings loaded at startup: the model list and the provider credentials.</summary>
    public AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            Settings = _settingsStore.Load();
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(
                $"{ex.Message}\n\nFile: {ex.FilePath}\n\nFix or delete the file, then start the application again.",
                "RubyPdfPlayer settings",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
