using System.Text.Json;
using System.Text.Json.Serialization;
using RubyPdfPlayer.Core.Interfaces;

namespace RubyPdfPlayer.Core.Settings;

/// <summary>Stores <see cref="AppSettings"/> as indented JSON in one file.</summary>
public sealed class JsonSettingsStore(string filePath) : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\settings.json</c></summary>
    public static string DefaultFilePath => AppFolders.SettingsFile;

    public string FilePath { get; } = string.IsNullOrWhiteSpace(filePath)
        ? throw new ArgumentException("The settings file path is empty.", nameof(filePath))
        : filePath;

    /// <summary>Uses <see cref="DefaultFilePath"/>.</summary>
    public JsonSettingsStore()
        : this(DefaultFilePath)
    {
    }

    public AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = AppSettings.CreateDefault();
            Save(defaults);
            return defaults;
        }

        AppSettings? settings;
        try
        {
            settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions);
        }
        catch (JsonException ex)
        {
            // Never overwrite a file the user edited: report it and let them fix it.
            throw new SettingsException($"The settings file is not valid: {ex.Message}", FilePath, ex);
        }
        catch (IOException ex)
        {
            throw new SettingsException($"The settings file can't be read: {ex.Message}", FilePath, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new SettingsException($"The settings file can't be read: {ex.Message}", FilePath, ex);
        }

        if (settings is null)
        {
            throw new SettingsException("The settings file is empty.", FilePath);
        }

        settings.Normalize();

        var invalid = settings.Models.Find(m => m.MaxOutputTokens <= 0);
        if (invalid is not null)
        {
            throw new SettingsException(
                $"The settings file is not valid: maxOutputTokens of {invalid.DisplayName} must be greater than 0.", FilePath);
        }

        return settings;
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
