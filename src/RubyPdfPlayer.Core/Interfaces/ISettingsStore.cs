using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Loads and saves <see cref="AppSettings"/>.</summary>
public interface ISettingsStore
{
    /// <summary>
    /// Loads the settings. When the file doesn't exist yet, it is created with
    /// <see cref="AppSettings.CreateDefault"/> and those defaults are returned.
    /// </summary>
    /// <exception cref="SettingsException">The file exists but can't be read or parsed.</exception>
    AppSettings Load();

    /// <summary>Saves the settings, creating the folder if needed. The API keys are encrypted.</summary>
    /// <exception cref="IOException">The file can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the file.</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The keys can't be encrypted.</exception>
    void Save(AppSettings settings);
}
