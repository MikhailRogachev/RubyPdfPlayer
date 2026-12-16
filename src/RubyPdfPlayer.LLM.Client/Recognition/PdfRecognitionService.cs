using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.Core.Validation;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;

namespace RubyPdfPlayer.LLM.Client.Recognition;

/// <summary>
/// Turns a PDF into an exercise JSON file for Audio:
/// check pages → send PDF and prompt to the model → check the answer and the characters → save.
/// Never throws for expected problems: every outcome comes back as a <see cref="RecognitionResult"/>
/// whose message the UI shows to the user. No file is written unless the result is Success.
/// </summary>
public sealed class PdfRecognitionService(
    AppSettings settings,
    IPdfInspector pdfInspector,
    IPromptStore promptStore,
    ILlmProviderFactory providerFactory,
    IExerciseStore exerciseStore,
    TimeProvider timeProvider)
{
    /// <param name="pdfPath">The PDF to process.</param>
    /// <param name="model">The model the user chose in the UI, or <c>null</c> for the default model from the settings.</param>
    /// <param name="overwrite">
    /// <c>false</c>: return <see cref="RecognitionStatus.AlreadyExists"/> when the exercise file exists, so the UI can ask.
    /// <c>true</c>: the user agreed to replace it.
    /// </param>
    public async Task<RecognitionResult> ProcessAsync(
        string pdfPath, LlmModel? model = null, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);
        var pdfName = Path.GetFileName(pdfPath);

        // 1. Model and key
        model ??= settings.Models.FirstOrDefault(m => m.Id == settings.DefaultModel);
        if (model is null || !settings.IsAvailable(model))
        {
            return Fail(RecognitionStatus.ModelUnavailable, model is null
                ? $"The default model \"{settings.DefaultModel}\" is not in the model list. Check settings.json."
                : $"{model.DisplayName} can't be used: add its model ID and the {model.Provider} API key to settings.json.");
        }

        // 2. PDF kind and page limit, before anything is sent
        LimitCheckResult pages;
        try
        {
            pages = InputLimitsValidator.CheckPdf(pdfPath, pdfInspector);
        }
        catch (FileNotFoundException)
        {
            return Fail(RecognitionStatus.InvalidPdf, $"The file {pdfName} was not found.");
        }
        catch (InvalidDataException)
        {
            return Fail(RecognitionStatus.InvalidPdf, $"{pdfName} is not a readable PDF file.");
        }
        catch (UnsupportedPdfException ex)
        {
            return ex.Reason == UnsupportedPdfReason.PasswordProtected
                ? Fail(RecognitionStatus.PasswordProtected,
                    $"{pdfName} is password-protected. Remove the protection and try again.")
                : Fail(RecognitionStatus.HasFormElements,
                    $"{pdfName} contains form elements, such as fields to fill in. Use a PDF without a form.");
        }

        if (!pages.IsValid)
        {
            return Fail(RecognitionStatus.TooManyPages,
                $"{pdfName} has {pages.Actual} pages. The limit is {pages.Limit} pages.");
        }

        // 3. Existing file: let the UI ask the user
        var jsonPath = exerciseStore.GetPath(pdfPath);
        if (!overwrite && exerciseStore.Exists(pdfPath))
        {
            return new RecognitionResult(RecognitionStatus.AlreadyExists,
                $"An exercise for {pdfName} already exists. Replace it?", jsonPath);
        }

        // 4. Prompt
        RenderedPrompt prompt;
        try
        {
            prompt = promptStore.Load().Render();
        }
        catch (PromptException ex)
        {
            return Fail(RecognitionStatus.PromptError, $"{ex.Message} File: {ex.FilePath}");
        }

        // 5. Call the model
        LlmResponse response;
        try
        {
            var provider = providerFactory.Get(model.Provider);
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath, cancellationToken);
            var credentials = settings.Credentials[model.Provider];
            response = await provider.RecognizeAsync(
                new LlmRequest(model.Id, credentials.ApiKey, pdfBytes, prompt.System, prompt.User),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Fail(RecognitionStatus.Cancelled, "Cancelled.");
        }
        catch (LlmApiException ex)
        {
            return Fail(RecognitionStatus.ApiError, ex.Message);
        }
        catch (NotSupportedException ex)
        {
            return Fail(RecognitionStatus.ModelUnavailable, ex.Message);
        }
        catch (IOException ex)
        {
            return Fail(RecognitionStatus.InvalidPdf, $"{pdfName} can't be read: {ex.Message}");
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
            return Fail(RecognitionStatus.InvalidResponse, ex.Message);
        }

        if (!LlmExerciseResponse.TryGetLanguage(answer.Language, out var language))
        {
            return Fail(RecognitionStatus.UnsupportedLanguage,
                $"{pdfName} is not in German, English or Russian, so it can't be used.");
        }

        var exercise = new ExerciseDocument
        {
            SourcePdf = pdfName,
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
            return Fail(RecognitionStatus.SaveFailed, $"The exercise file {jsonPath} can't be saved: {ex.Message}");
        }
    }

    private static RecognitionResult Fail(RecognitionStatus status, string message) => new(status, message);
}
