using System.Text.Json.Serialization;

namespace RubyPdfPlayer.Core.Settings;

/// <summary>The credentials for one provider. Readable only in memory: <see cref="JsonSettingsStore"/> encrypts them in the file.</summary>
public sealed class ProviderCredentials
{
    public string ApiKey { get; set; } = string.Empty;

    [JsonIgnore]
    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>Never prints the key, so it can't end up in logs or error messages.</summary>
    public override string ToString() => HasApiKey ? "ApiKey = ***" : "ApiKey = (empty)";
}
