using System.Text.Json;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>
/// Reads the prompt from <c>%USERPROFILE%\.rubypdfplayer\prompt.json</c>, so it can be edited without rebuilding.
/// On first run the file is created from the default prompt built into this assembly.
/// </summary>
public sealed class JsonPromptStore(string filePath) : IPromptStore
{
    private const string DefaultPromptResource = "RubyPdfPlayer.LLM.Client.Prompts.DefaultPrompt.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public string FilePath { get; } = string.IsNullOrWhiteSpace(filePath)
        ? throw new ArgumentException("The prompt file path is empty.", nameof(filePath))
        : filePath;

    /// <summary>Uses <see cref="AppFolders.PromptFile"/>.</summary>
    public JsonPromptStore()
        : this(AppFolders.PromptFile)
    {
    }

    /// <summary>The default prompt text, as shipped with the application.</summary>
    public static string DefaultPromptJson
    {
        get
        {
            using var stream = typeof(JsonPromptStore).Assembly.GetManifestResourceStream(DefaultPromptResource)
                ?? throw new InvalidOperationException($"The embedded resource {DefaultPromptResource} is missing.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }

    public PromptTemplate Load()
    {
        string json;
        if (File.Exists(FilePath))
        {
            try
            {
                json = File.ReadAllText(FilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new PromptException($"The prompt file can't be read: {ex.Message}", FilePath, ex);
            }
        }
        else
        {
            json = DefaultPromptJson;
            try
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(FilePath));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new PromptException($"The prompt file can't be created: {ex.Message}", FilePath, ex);
            }
        }

        PromptTemplate? prompt;
        try
        {
            prompt = JsonSerializer.Deserialize<PromptTemplate>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            // Never overwrite a file the user edited: report it and let them fix it.
            throw new PromptException($"The prompt file is not valid: {ex.Message}", FilePath, ex);
        }

        if (prompt?.System is not { Count: > 0 } || prompt.User is not { Count: > 0 })
        {
            throw new PromptException("The prompt file must have non-empty \"system\" and \"user\" lists.", FilePath);
        }

        return prompt;
    }
}
