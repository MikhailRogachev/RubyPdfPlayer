namespace RubyPdfPlayer.LLM.Client.Recognition;

/// <summary>The outcome of turning a PDF into an exercise file.</summary>
public enum RecognitionStatus
{
    /// <summary>The exercise file was written.</summary>
    Success,

    /// <summary>A file for this PDF and language already exists. The UI asks the user, then calls again with overwrite.</summary>
    AlreadyExists,

    /// <summary>The PDF file is missing, can't be read, or is not a readable PDF.</summary>
    InvalidPdf,

    /// <summary>The PDF is password-protected. The LLM was not called.</summary>
    PasswordProtected,

    /// <summary>The PDF has form elements. The LLM was not called.</summary>
    HasFormElements,

    /// <summary>The PDF has more pages than allowed. The LLM was not called.</summary>
    TooManyPages,

    /// <summary>The model has no ID or no API key, or the default model is not in the model list.</summary>
    ModelUnavailable,

    /// <summary>The prompt file can't be created or read, or is not valid.</summary>
    PromptError,

    /// <summary>The provider's API failed.</summary>
    ApiError,

    /// <summary>The model took too long to answer.</summary>
    TimedOut,

    /// <summary>The model declined to process the PDF.</summary>
    Refused,

    /// <summary>The model's answer doesn't match the exercise format.</summary>
    InvalidResponse,

    /// <summary>The PDF has no text in the language the user chose.</summary>
    LanguageNotFound,

    /// <summary>The document has more characters than allowed.</summary>
    TooManyCharacters,

    /// <summary>The exercise file can't be written.</summary>
    SaveFailed,

    /// <summary>The user cancelled.</summary>
    Cancelled,
}

/// <summary>
/// What happened, with a message for the user. On anything but <see cref="RecognitionStatus.Success"/>
/// no file was written; <see cref="JsonPath"/> is set for Success and AlreadyExists.
/// </summary>
public sealed record RecognitionResult(RecognitionStatus Status, string Message, string? JsonPath = null)
{
    public bool IsSuccess => Status == RecognitionStatus.Success;
}
