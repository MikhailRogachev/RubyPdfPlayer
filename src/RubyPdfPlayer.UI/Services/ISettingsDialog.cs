using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Opens the settings window.</summary>
public interface ISettingsDialog
{
    /// <summary>Shows the window and waits until it is closed.</summary>
    /// <returns>Whether the user saved the settings.</returns>
    /// <exception cref="SettingsException">The settings file can't be read.</exception>
    bool Show();
}
