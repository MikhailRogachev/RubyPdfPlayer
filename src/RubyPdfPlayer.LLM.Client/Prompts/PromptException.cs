namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>The prompt file exists but can't be read or is not valid.</summary>
public sealed class PromptException(string message, string filePath, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string FilePath { get; } = filePath;
}
