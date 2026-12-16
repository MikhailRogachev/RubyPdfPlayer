namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>Loads the prompt sent with every PDF.</summary>
public interface IPromptStore
{
    /// <summary>
    /// Loads the prompt. When the file doesn't exist yet, it is created with the default prompt.
    /// </summary>
    /// <exception cref="PromptException">The file can't be created or read, or is not valid.</exception>
    PromptTemplate Load();
}
