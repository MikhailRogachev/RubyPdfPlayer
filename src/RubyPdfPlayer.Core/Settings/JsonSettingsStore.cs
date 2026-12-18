using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using RubyPdfPlayer.Core.Interfaces;

namespace RubyPdfPlayer.Core.Settings;

/// <summary>
/// Stores <see cref="AppSettings"/> as indented JSON in one file. With a protector, the API keys are encrypted in the file.
/// A key that the user typed into the file as plain text works too, and is encrypted when it is loaded.
/// </summary>
public sealed class JsonSettingsStore(string filePath, ISecretProtector? protector = null) : ISettingsStore
{
    /// <summary>Marks an encrypted key in the file.</summary>
    public const string EncryptedPrefix = "encrypted:";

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
    public JsonSettingsStore(ISecretProtector? protector = null)
        : this(DefaultFilePath, protector)
    {
    }

    /// <summary>Why plain keys in the file could not be encrypted by <see cref="Load"/>. The settings work anyway: the caller logs it.</summary>
    public Exception? EncryptionError { get; private set; }

    public AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = AppSettings.CreateDefault();
            Save(defaults);
            return defaults;
        }

        AppSettings? settings;
        string json;
        try
        {
            json = File.ReadAllText(FilePath);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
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

        var plainKeys = ReadKeys(settings);
        if (protector is not null && plainKeys.Count > 0)
        {
            EncryptFile(json, plainKeys, settings);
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

        Write(JsonSerializer.Serialize(
            new AppSettings
            {
                DefaultModel = settings.DefaultModel,
                Models = settings.Models,
                Theme = settings.Theme,
                Credentials = settings.Credentials.ToDictionary(pair => pair.Key, pair => Protect(pair.Value)),
                Speech = Protect(settings.Speech),
            },
            JsonOptions));
    }

    private ProviderCredentials Protect(ProviderCredentials? credentials) => new()
    {
        ApiKey = credentials is not { HasApiKey: true } ? string.Empty
            : protector is null ? credentials.ApiKey
            : EncryptedPrefix + protector.Protect(credentials.ApiKey),
    };

    /// <summary>Decrypts the keys, and returns those that are plain text in the file.</summary>
    private List<string> ReadKeys(AppSettings settings)
    {
        var plainKeys = new List<string>();
        foreach (var credentials in settings.Credentials.Values.Append(settings.Speech))
        {
            if (credentials is not { HasApiKey: true })
            {
                continue;
            }

            if (!credentials.ApiKey.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                plainKeys.Add(credentials.ApiKey);
                continue;
            }

            try
            {
                credentials.ApiKey = protector?.Unprotect(credentials.ApiKey[EncryptedPrefix.Length..]) ?? string.Empty;
            }
            catch (CryptographicException)
            {
                credentials.ApiKey = string.Empty;
            }

            settings.HasUnreadableKeys |= !credentials.HasApiKey;
        }

        return plainKeys;
    }

    /// <summary>Replaces only the plain keys in the file, so the comments and the format of the user stay.</summary>
    private void EncryptFile(string json, List<string> plainKeys, AppSettings settings)
    {
        EncryptionError = null;
        try
        {
            var literals = plainKeys.Distinct().ToDictionary(key => $"\"{key}\"", key => key);
            if (literals.Keys.Any(literal => !json.Contains(literal, StringComparison.Ordinal)))
            {
                // A key with escaped characters: write the whole file again.
                Save(settings);
                return;
            }

            foreach (var (literal, key) in literals)
            {
                json = json.Replace(literal, $"\"{EncryptedPrefix}{protector!.Protect(key)}\"", StringComparison.Ordinal);
            }

            Write(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            EncryptionError = ex;
        }
    }

    /// <summary>Writes a temporary file first, so a failure never leaves half a file.</summary>
    private void Write(string json)
    {
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, FilePath, overwrite: true);
    }
}
