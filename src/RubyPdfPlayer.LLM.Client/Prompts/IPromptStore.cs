namespace RubyPdfPlayer.LLM.Client.Prompts;

/// <summary>Loads the prompt sent with every PDF.</summary>
public interface IPromptStore
{
    /// <summary>
    /// Loads the prompt. When the file doesn't exist yet, it is created with the default prompt.
    /// </summary>
    /// <exception cref="PromptException">The file exists but can't be read or is not valid.</exception>
    PromptTemplate Load();
}
