namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>The prompt file can't be created or read, or is not valid.</summary>
public sealed class PromptException(string message, string filePath, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string FilePath { get; } = filePath;
}
