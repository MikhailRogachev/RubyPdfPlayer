namespace RubyPdfPlayer.Core.Settings;

/// <summary>The settings file exists but can't be read or parsed.</summary>
public sealed class SettingsException(string message, string filePath, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string FilePath { get; } = filePath;
}
