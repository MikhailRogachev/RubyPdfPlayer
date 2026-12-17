using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.Core.Validation;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Tests.Recognition;

[TestFixture]
public class PdfRecognitionServiceTests
{
    private const string AnswerJson = """
        {
          "language": "de",
          "speakers": [
            { "id": "S1", "name": "Anna", "gender": "female" },
            { "id": "S2", "name": "Herr Weber", "gender": "male" },
            { "id": "N", "name": "Narrator", "gender": "unknown" }
          ],
          "segments": [
            { "speaker": "N", "text": "Im Café." },
            { "speaker": "S1", "text": "Guten Tag, ich hätte gern einen Kaffee." },
            { "speaker": "S2", "text": "Gern. Mit Milch?" }
          ]
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private string _tempDir = null!;
    private string _pdfPath = null!;
    private AppSettings _settings = null!;
    private FakePdfInspector _pdfInspector = null!;
    private FakePromptStore _promptStore = null!;
    private FakeProvider _anthropic = null!;
    private FakeProvider _google = null!;
    private JsonExerciseStore _exerciseStore = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _pdfPath = Path.Combine(_tempDir, "Lektion5.pdf");
        File.WriteAllBytes(_pdfPath, [0x25, 0x50, 0x44, 0x46]);

        _settings = AppSettings.CreateDefault();
        _settings.Credentials[LlmProvider.Anthropic].ApiKey = "anthropic-key";

        _pdfInspector = new FakePdfInspector(2);
        _promptStore = new FakePromptStore();
        _anthropic = new FakeProvider(LlmProvider.Anthropic) { Response = LlmResponse.FromJson(AnswerJson) };
        _google = new FakeProvider(LlmProvider.Google) { Response = LlmResponse.FromJson(AnswerJson) };
        _exerciseStore = new JsonExerciseStore(Path.Combine(_tempDir, "exercises"));
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_tempDir, recursive: true);
    }

    private PdfRecognitionService CreateService() => new(
        _settings, _pdfInspector, _promptStore, new LlmProviderFactory(_anthropic, _google), _exerciseStore,
        new FixedTimeProvider(Now));

    private string ExpectedJsonPath => Path.Combine(_tempDir, "exercises", "Lektion5.de.json");

    [Test]
    public async Task Success_SavesExerciseWithAllFields()
    {
        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
        var exercise = _exerciseStore.Load(result.JsonPath!);
        Assert.Multiple(() =>
        {
            Assert.That(result.JsonPath, Is.EqualTo(ExpectedJsonPath));
            Assert.That(result.Message, Does.Contain("2 person(s)").And.Contain("3 segment(s)"));
            Assert.That(exercise.SourcePdf, Is.EqualTo("Lektion5.pdf"));
            Assert.That(exercise.Model, Is.EqualTo("claude-opus-5-5"));
            Assert.That(exercise.CreatedAt, Is.EqualTo(Now));
            Assert.That(exercise.Language, Is.EqualTo(ExerciseLanguage.De));
            Assert.That(exercise.Speakers, Has.Count.EqualTo(3));
            Assert.That(exercise.Segments[1].Text, Is.EqualTo("Guten Tag, ich hätte gern einen Kaffee."));
        });
    }

    [Test]
    public async Task Success_SendsPdfPromptModelAndKeyToProvider()
    {
        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        var request = _anthropic.LastRequest!;
        Assert.Multiple(() =>
        {
            Assert.That(_anthropic.Calls, Is.EqualTo(1));
            Assert.That(_google.Calls, Is.Zero);
            Assert.That(request.ModelId, Is.EqualTo("claude-opus-5-5"));
            Assert.That(request.ApiKey, Is.EqualTo("anthropic-key"));
            Assert.That(request.PdfBytes, Is.EqualTo(File.ReadAllBytes(_pdfPath)));
            Assert.That(request.SystemPrompt, Is.EqualTo($"Max {InputLimits.MaxPages} pages."));
            Assert.That(request.UserPrompt, Is.EqualTo("Recognize German."));
            Assert.That(request.ToString(), Does.Not.Contain("anthropic-key"));
        });
    }

    [Test]
    public async Task MaxOutputTokens_OfTheModelIsSentToProvider()
    {
        _settings.Models[0] = _settings.Models[0] with { MaxOutputTokens = 12_345 };

        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.That(_anthropic.LastRequest!.MaxOutputTokens, Is.EqualTo(12_345));
    }

    [Test]
    public async Task DefaultModelFromGoogle_UsesGeminiProvider()
    {
        _settings.Models[1] = _settings.Models[1] with { Id = "gemini-test-id" };
        _settings.Credentials[LlmProvider.Google].ApiKey = "google-key";
        _settings.DefaultModel = "gemini-test-id";

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
            Assert.That(_google.LastRequest!.ApiKey, Is.EqualTo("google-key"));
            Assert.That(_anthropic.Calls, Is.Zero);
        });
    }

    [Test]
    public async Task ChosenModel_IsUsedInsteadOfDefault()
    {
        var chosen = _settings.Models[1] with { Id = "gemini-test-id" };
        _settings.Models[1] = chosen;
        _settings.Credentials[LlmProvider.Google].ApiKey = "google-key";

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, chosen);

        Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
        Assert.Multiple(() =>
        {
            Assert.That(_google.LastRequest!.ModelId, Is.EqualTo("gemini-test-id"));
            Assert.That(_anthropic.Calls, Is.Zero);
            Assert.That(_exerciseStore.Load(result.JsonPath!).Model, Is.EqualTo("gemini-test-id"));
            Assert.That(_settings.DefaultModel, Is.EqualTo("claude-opus-5-5"), "choosing a model doesn't change the default");
        });
    }

    [Test]
    public async Task ChosenModelWithoutApiKey_IsModelUnavailable()
    {
        var chosen = _settings.Models[1] with { Id = "gemini-test-id" };

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, chosen);

        AssertFailed(result, RecognitionStatus.ModelUnavailable, "Gemini 4 Hydrogen", "Google API key");
        Assert.That(_anthropic.Calls, Is.Zero, "the default model is not used instead");
    }

    [Test]
    public async Task TooManyPages_DoesNotCallModel()
    {
        _pdfInspector.Pages = 4;

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.TooManyPages, "4 pages", "limit is 3");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task ThreePages_IsAllowed()
    {
        _pdfInspector.Pages = 3;

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
    }

    [Test]
    public async Task MissingPdf_IsInvalidPdf()
    {
        _pdfInspector.Error = new FileNotFoundException();

        var result = await CreateService().ProcessAsync(Path.Combine(_tempDir, "missing.pdf"), ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.InvalidPdf, "missing.pdf", "not found");
    }

    [Test]
    public async Task UnreadablePdf_IsInvalidPdf()
    {
        _pdfInspector.Error = new InvalidDataException();

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.InvalidPdf, "not a readable PDF");
    }

    [TestCase(UnsupportedPdfReason.PasswordProtected, RecognitionStatus.PasswordProtected, "password-protected")]
    [TestCase(UnsupportedPdfReason.HasFormElements, RecognitionStatus.HasFormElements, "form elements")]
    public async Task UnsupportedPdf_IsReportedWithoutCallingModel(
        UnsupportedPdfReason reason, RecognitionStatus expected, string messagePart)
    {
        _pdfInspector.Error = new UnsupportedPdfException(reason, _pdfPath);

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, expected, "Lektion5.pdf", messagePart);
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task NoApiKey_IsModelUnavailable()
    {
        _settings.Credentials[LlmProvider.Anthropic].ApiKey = string.Empty;

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.ModelUnavailable, "Claude Opus 5.5", "Anthropic API key");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task DefaultModelNotInList_IsModelUnavailable()
    {
        _settings.DefaultModel = "unknown-model";

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.ModelUnavailable, "unknown-model");
    }

    [Test]
    public async Task GeminiWithoutModelId_IsModelUnavailable()
    {
        _settings.Credentials[LlmProvider.Google].ApiKey = "google-key";
        _settings.DefaultModel = string.Empty;
        _settings.Models[1] = _settings.Models[1] with { Id = string.Empty };

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.ModelUnavailable, "Gemini 4 Hydrogen", "model ID");
    }

    [Test]
    public async Task ExistingExercise_ReturnsAlreadyExistsWithoutCallingModel()
    {
        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);
        var before = File.ReadAllText(ExpectedJsonPath);

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(RecognitionStatus.AlreadyExists));
            Assert.That(result.JsonPath, Is.EqualTo(ExpectedJsonPath));
            Assert.That(result.Message, Does.Contain("Lektion5.pdf"));
            Assert.That(_anthropic.Calls, Is.EqualTo(1));
            Assert.That(File.ReadAllText(ExpectedJsonPath), Is.EqualTo(before));
        });
    }

    [Test]
    public async Task ExistingExercise_WithOverwrite_ReplacesIt()
    {
        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);
        _anthropic.Response = LlmResponse.FromJson(AnswerJson.Replace("Im Café.", "Im Restaurant."));

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, overwrite: true);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
            Assert.That(_exerciseStore.Load(ExpectedJsonPath).Segments[0].Text, Is.EqualTo("Im Restaurant."));
        });
    }

    [Test]
    public async Task ExistingExercise_WithOverwrite_KeepsTheNameOfTheUser()
    {
        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);
        var saved = _exerciseStore.Load(ExpectedJsonPath);
        saved.Title = "Mein Text";
        _exerciseStore.Update(ExpectedJsonPath, saved);

        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, overwrite: true);

        Assert.That(_exerciseStore.Load(ExpectedJsonPath).Title, Is.EqualTo("Mein Text"));
    }

    [Test]
    public async Task InvalidPromptFile_IsPromptError()
    {
        _promptStore.Error = new PromptException("The prompt file is not valid.", @"C:\x\prompt.json");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.PromptError, "not valid", @"C:\x\prompt.json");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task ApiFailure_IsApiError()
    {
        _anthropic.Error = new LlmApiException("The Anthropic API call failed: 401");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.ApiError, "401");
    }

    [Test]
    public async Task Refusal_IsRefused()
    {
        _anthropic.Response = LlmResponse.Refused("The model declined.");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.Refused, "declined");
    }

    [Test]
    public async Task Cancellation_IsCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, cancellationToken: cancellation.Token);

        AssertFailed(result, RecognitionStatus.Cancelled);
    }

    [Test]
    public async Task SdkTimeout_IsTimedOutNotCancelled()
    {
        _anthropic.Error = new TaskCanceledException("timeout", new TimeoutException());

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.TimedOut, "Claude Opus 5.5", "too long", "Lektion5.pdf");
    }

    [Test]
    public async Task ModelNeverAnswers_IsStoppedByTimeLimit()
    {
        _anthropic.NeverAnswers = true;
        var service = new PdfRecognitionService(
            _settings, _pdfInspector, _promptStore, new LlmProviderFactory(_anthropic, _google), _exerciseStore,
            new ImmediateTimerProvider());

        var result = await service.ProcessAsync(_pdfPath, ExerciseLanguage.De).WaitAsync(TimeSpan.FromSeconds(10));

        AssertFailed(result, RecognitionStatus.TimedOut, "too long");
    }

    [Test]
    public async Task UserCancelsWhileModelWorks_IsCancelled()
    {
        _anthropic.NeverAnswers = true;
        using var cancellation = new CancellationTokenSource();

        var running = CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De, cancellationToken: cancellation.Token);
        cancellation.Cancel();
        var result = await running.WaitAsync(TimeSpan.FromSeconds(10));

        AssertFailed(result, RecognitionStatus.Cancelled);
    }

    [Test]
    public async Task PdfCannotBeInspected_IsInvalidPdf([Values] bool noAccess)
    {
        _pdfInspector.Error = noAccess ? new UnauthorizedAccessException() : new IOException("locked");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.InvalidPdf, "Lektion5.pdf", "can't be read");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task PdfCannotBeReadForUpload_IsInvalidPdf()
    {
        // Reading a folder as a file fails with UnauthorizedAccessException.
        var folder = Path.Combine(_tempDir, "folder.pdf");
        Directory.CreateDirectory(folder);

        var result = await CreateService().ProcessAsync(folder, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.InvalidPdf, "folder.pdf", "can't be read");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task Failure_IsLoggedWithExceptionAndWithoutKey()
    {
        var logger = new FakeLogger();
        var error = new TaskCanceledException();
        _anthropic.Error = error;
        var service = new PdfRecognitionService(
            _settings, _pdfInspector, _promptStore, new LlmProviderFactory(_anthropic, _google), _exerciseStore,
            new FixedTimeProvider(Now), logger);

        var result = await service.ProcessAsync(_pdfPath, ExerciseLanguage.De);

        Assert.That(logger.Entries, Has.Count.EqualTo(1));
        var (level, exception, message) = logger.Entries[0];
        Assert.Multiple(() =>
        {
            Assert.That(level, Is.EqualTo(LogLevel.Error));
            Assert.That(exception, Is.SameAs(error));
            Assert.That(message, Does.Contain("TimedOut").And.Contain(result.Message));
            Assert.That(message, Does.Not.Contain("anthropic-key"));
        });
    }

    [TestCase("not json at all")]
    [TestCase("""{ "language": "de", "speakers": [], "segments": [ { "speaker": "S1", "text": "x" } ] }""")]
    public async Task BadAnswer_IsInvalidResponse(string json)
    {
        _anthropic.Response = LlmResponse.FromJson(json);

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.InvalidResponse);
    }

    [Test]
    public async Task ChosenLanguageNotInPdf_IsLanguageNotFound()
    {
        _anthropic.Response = LlmResponse.FromJson("""{ "language": "other", "speakers": [], "segments": [] }""");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.LanguageNotFound, "Lektion5.pdf has no German text");
    }

    [Test]
    public async Task AnswerInAnotherLanguage_IsInvalidResponse()
    {
        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.Ru);

        AssertFailed(result, RecognitionStatus.InvalidResponse, "German text instead of Russian");
    }

    [Test]
    public async Task ExerciseInAnotherLanguage_IsNotReplaced()
    {
        await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);
        _anthropic.Response = LlmResponse.FromJson(AnswerJson.Replace("\"de\"", "\"ru\""));

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.Ru);

        Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
        Assert.That(File.Exists(ExpectedJsonPath), Is.True);
        Assert.That(result.JsonPath, Does.EndWith("Lektion5.ru.json"));
    }

    [Test]
    public async Task DocumentOverCharacterLimit_DoesNotCallModel()
    {
        _pdfInspector.Characters = InputLimits.MaxCharacters + 1;

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.TooManyCharacters, "10001 characters", "10000 for the whole document");
        Assert.That(_anthropic.Calls, Is.Zero);
    }

    [Test]
    public async Task TextOverLimit_IsTooManyCharacters()
    {
        var longText = new string('a', InputLimits.MaxCharacters + 1);
        _anthropic.Response = LlmResponse.FromJson(
            $$"""{ "language": "en", "speakers": [ { "id": "N", "name": "Narrator", "gender": "unknown" } ], "segments": [ { "speaker": "N", "text": "{{longText}}" } ] }""");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.En);

        AssertFailed(result, RecognitionStatus.TooManyCharacters, "10001 characters", "limit is 10000");
    }

    [Test]
    public async Task TextAtLimit_IsSaved()
    {
        var text = new string('a', InputLimits.MaxCharacters);
        _anthropic.Response = LlmResponse.FromJson(
            $$"""{ "language": "en", "speakers": [ { "id": "N", "name": "Narrator", "gender": "unknown" } ], "segments": [ { "speaker": "N", "text": "{{text}}" } ] }""");

        var result = await CreateService().ProcessAsync(_pdfPath, ExerciseLanguage.En);

        Assert.That(result.Status, Is.EqualTo(RecognitionStatus.Success), result.Message);
    }

    [Test]
    public async Task SaveFailure_IsSaveFailed()
    {
        // A file where the exercises folder should be makes the folder impossible to create.
        var blocked = new JsonExerciseStore(Path.Combine(_tempDir, "blocked"));
        File.WriteAllText(Path.Combine(_tempDir, "blocked"), "not a folder");
        var service = new PdfRecognitionService(
            _settings, _pdfInspector, _promptStore, new LlmProviderFactory(_anthropic, _google), blocked,
            new FixedTimeProvider(Now));

        var result = await service.ProcessAsync(_pdfPath, ExerciseLanguage.De);

        AssertFailed(result, RecognitionStatus.SaveFailed, "can't be saved");
    }

    [TestCase("")]
    [TestCase(" ")]
    public void EmptyPath_Throws(string path)
    {
        Assert.ThrowsAsync<ArgumentException>(() => CreateService().ProcessAsync(path, ExerciseLanguage.De));
    }

    private void AssertFailed(RecognitionResult result, RecognitionStatus expected, params string[] messageParts)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(expected), result.Message);
            Assert.That(result.IsSuccess, Is.False);
            foreach (var part in messageParts)
            {
                Assert.That(result.Message, Does.Contain(part));
            }

            if (expected != RecognitionStatus.AlreadyExists)
            {
                Assert.That(Directory.Exists(Path.Combine(_tempDir, "exercises"))
                    && Directory.EnumerateFiles(Path.Combine(_tempDir, "exercises")).Any(), Is.False,
                    "no exercise file is written on failure");
            }
        });
    }

    private sealed class FakePdfInspector(int pages) : IPdfInspector
    {
        public int Pages { get; set; } = pages;

        public int Characters { get; set; }

        public Exception? Error { get; set; }

        public int GetCharacterCount(string pdfPath) => Characters;

        public int GetPageCount(string pdfPath) => Error is null ? Pages : throw Error;
    }

    private sealed class FakePromptStore : IPromptStore
    {
        public PromptException? Error { get; set; }

        public PromptTemplate Load() => Error is not null
            ? throw Error
            : new PromptTemplate { System = ["Max {MaxPages} pages."], User = ["Recognize {Language}."] };
    }

    private sealed class FakeProvider(LlmProvider provider) : ILlmProvider
    {
        public LlmProvider Provider => provider;

        public LlmResponse Response { get; set; } = LlmResponse.FromJson("{}");

        public Exception? Error { get; set; }

        public bool NeverAnswers { get; set; }

        public int Calls { get; private set; }

        public LlmRequest? LastRequest { get; private set; }

        public Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            LastRequest = request;
            if (NeverAnswers)
            {
                return Task.Delay(Timeout.Infinite, cancellationToken)
                    .ContinueWith<LlmResponse>(_ => throw new OperationCanceledException(cancellationToken), TaskScheduler.Default);
            }

            return Error is null ? Task.FromResult(Response) : Task.FromException<LlmResponse>(Error);
        }

        public Task CheckAsync(string modelId, string apiKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>Every time limit runs out at once.</summary>
    private sealed class ImmediateTimerProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.FromMilliseconds(50), period);
    }

    private sealed class FakeLogger : ILogger<PdfRecognitionService>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception, formatter(state, exception)));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
