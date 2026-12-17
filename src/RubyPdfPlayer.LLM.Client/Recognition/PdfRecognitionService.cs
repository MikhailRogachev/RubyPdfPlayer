using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.Core.Validation;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;

namespace RubyPdfPlayer.LLM.Client.Recognition;

/// <summary>
/// Turns a PDF into an exercise JSON file for Audio:
/// check pages and characters → send PDF and prompt to the model → check the answer → save.
/// Never throws for expected problems: every outcome comes back as a <see cref="RecognitionResult"/>
/// whose message the UI shows to the user. Every failure is logged. No file is written unless the result is Success.
/// </summary>
public sealed class PdfRecognitionService(
    AppSettings settings,
    IPdfInspector pdfInspector,
    IPromptStore promptStore,
    ILlmProviderFactory providerFactory,
    IExerciseStore exerciseStore,
    TimeProvider timeProvider,
    ILogger<PdfRecognitionService>? logger = null)
{
    /// <summary>The longest time to wait for the model, including the SDK's own retries.</summary>
    public static readonly TimeSpan ModelTimeout = TimeSpan.FromMinutes(5);

    private readonly ILogger _logger = logger ?? NullLogger<PdfRecognitionService>.Instance;

    /// <param name="pdfPath">The PDF to process.</param>
    /// <param name="language">The exercise gets only the text in this language; other languages in the PDF are left out.</param>
    /// <param name="model">The model the user chose in the UI, or <c>null</c> for the default model from the settings.</param>
    /// <param name="overwrite">
    /// <c>false</c>: return <see cref="RecognitionStatus.AlreadyExists"/> when the exercise file exists, so the UI can ask.
    /// <c>true</c>: the user agreed to replace it.
    /// </param>
    public async Task<RecognitionResult> ProcessAsync(
        string pdfPath, ExerciseLanguage language, LlmModel? model = null, bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);
        var pdfName = Path.GetFileName(pdfPath);

        // 1. Model and key
        model ??= settings.Models.FirstOrDefault(m => m.Id == settings.DefaultModel);
        if (model is null || !settings.IsAvailable(model))
        {
            return Fail(RecognitionStatus.ModelUnavailable, model is null
                ? $"The default model \"{settings.DefaultModel}\" is not in the model list. Choose another default model in the settings."
                : $"{model.DisplayName} can't be used: add its model ID and the {model.Provider} API key in the settings.");
        }

        // 2. PDF kind and limits, before anything is sent
        LimitCheckResult limits;
        try
        {
            limits = InputLimitsValidator.CheckPdf(pdfPath, pdfInspector);
        }
        catch (FileNotFoundException ex)
        {
            return Fail(RecognitionStatus.InvalidPdf, $"The file {pdfName} was not found.", ex);
        }
        catch (InvalidDataException ex)
        {
            return Fail(RecognitionStatus.InvalidPdf, $"{pdfName} is not a readable PDF file.", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return CannotRead(pdfName, ex);
        }
        catch (UnsupportedPdfException ex)
        {
            return ex.Reason == UnsupportedPdfReason.PasswordProtected
                ? Fail(RecognitionStatus.PasswordProtected,
                    $"{pdfName} is password-protected. Remove the protection and try again.")
                : Fail(RecognitionStatus.HasFormElements,
                    $"{pdfName} contains form elements, such as fields to fill in. Use a PDF without a form.");
        }

        if (limits.Violation == LimitViolation.TooManyPages)
        {
            return Fail(RecognitionStatus.TooManyPages,
                $"{pdfName} has {limits.Actual} pages. The limit is {limits.Limit} pages.");
        }

        if (limits.Violation == LimitViolation.TooManyCharacters)
        {
            return Fail(RecognitionStatus.TooManyCharacters,
                $"{pdfName} has {limits.Actual} characters. The limit is {limits.Limit} for the whole document.");
        }

        // 3. Existing file: let the UI ask the user
        var jsonPath = exerciseStore.GetPath(pdfPath, language);
        if (!overwrite && exerciseStore.Exists(pdfPath, language))
        {
            return new RecognitionResult(RecognitionStatus.AlreadyExists,
                $"The {language.ToDisplayName()} text of {pdfName} already exists. Replace it?", jsonPath);
        }

        // 4. Prompt
        RenderedPrompt prompt;
        try
        {
            prompt = promptStore.Load().Render(language);
        }
        catch (PromptException ex)
        {
            return Fail(RecognitionStatus.PromptError, $"{ex.Message} File: {ex.FilePath}", ex);
        }

        // 5. Call the model
        LlmResponse response;
        using var timeout = new CancellationTokenSource(ModelTimeout, timeProvider);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var provider = providerFactory.Get(model.Provider);
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath, stop.Token);
            var credentials = settings.Credentials[model.Provider];
            response = await provider.RecognizeAsync(
                new LlmRequest(model.Id, credentials.ApiKey, pdfBytes, prompt.System, prompt.User, model.MaxOutputTokens),
                stop.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail(RecognitionStatus.Cancelled, "Cancelled.");
        }
        catch (OperationCanceledException ex)
        {
            // Our own time limit or the SDK's: the user didn't cancel.
            return Fail(RecognitionStatus.TimedOut,
                $"{model.DisplayName} took too long to answer, so {pdfName} was not processed. Try again later or choose another model.", ex);
        }
        catch (LlmApiException ex)
        {
            return Fail(RecognitionStatus.ApiError, ex.Message, ex);
        }
        catch (NotSupportedException ex)
        {
            return Fail(RecognitionStatus.ModelUnavailable, ex.Message, ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return CannotRead(pdfName, ex);
        }

        if (response.IsRefused)
        {
            return Fail(RecognitionStatus.Refused, response.RefusalReason!);
        }

        // 6. Check the answer
        LlmExerciseResponse answer;
        try
        {
            answer = LlmExerciseResponse.Parse(response.Json);
        }
        catch (InvalidDataException ex)
        {
            return Fail(RecognitionStatus.InvalidResponse, ex.Message, ex);
        }

        if (!LlmExerciseResponse.TryGetLanguage(answer.Language, out var answerLanguage))
        {
            return Fail(RecognitionStatus.LanguageNotFound, $"{pdfName} has no {language.ToDisplayName()} text.");
        }

        if (answerLanguage != language)
        {
            return Fail(RecognitionStatus.InvalidResponse,
                $"The model returned {answerLanguage.ToDisplayName()} text instead of {language.ToDisplayName()}. Try again.");
        }

        var exercise = new ExerciseDocument
        {
            SourcePdf = pdfName,
            Title = GetTitle(jsonPath),
            Model = model.Id,
            CreatedAt = timeProvider.GetUtcNow(),
            Language = language,
            Speakers = answer.Speakers,
            Segments = answer.Segments,
        };

        var characters = InputLimitsValidator.CheckText(exercise.FullText);
        if (!characters.IsValid)
        {
            return Fail(RecognitionStatus.TooManyCharacters,
                $"The text in {pdfName} has {characters.Actual} characters. The limit is {characters.Limit}.");
        }

        // 7. Save for Audio
        try
        {
            var savedPath = exerciseStore.Save(exercise);
            return new RecognitionResult(RecognitionStatus.Success,
                $"{pdfName} is ready: {exercise.PersonCount} person(s), {exercise.Segments.Count} segment(s).", savedPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(RecognitionStatus.SaveFailed, $"The exercise file {jsonPath} can't be saved: {ex.Message}", ex);
        }
    }

    /// <summary>The user's name for the exercise that is replaced, so it isn't lost.</summary>
    private string? GetTitle(string jsonPath)
    {
        try
        {
            return exerciseStore.Load(jsonPath).Title;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // There is no exercise yet, or it is damaged.
            return null;
        }
    }

    private RecognitionResult CannotRead(string pdfName, Exception exception) => Fail(RecognitionStatus.InvalidPdf,
        $"{pdfName} can't be read. Check that no other program has locked it and that you have access to it.", exception);

    /// <summary>Logs the failure and returns it for the UI. Messages never contain API keys or the text of the PDF.</summary>
    private RecognitionResult Fail(RecognitionStatus status, string message, Exception? exception = null)
    {
        var level = exception is not null ? LogLevel.Error
            : status == RecognitionStatus.Cancelled ? LogLevel.Information
            : LogLevel.Warning;
        _logger.Log(level, exception, "PDF recognition stopped with {Status}: {Message}", status, message);

        return new RecognitionResult(status, message);
    }
}
