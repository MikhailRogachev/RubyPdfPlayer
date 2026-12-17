using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.LLM.Client.Recognition;
using RubyPdfPlayer.UI.Services;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI.Tests.ViewModels;

[TestFixture]
public class MainViewModelTests
{
    private const string AnswerJson = """
        {
          "language": "de",
          "speakers": [
            { "id": "S1", "name": "Anna", "gender": "female" },
            { "id": "N", "name": "Narrator", "gender": "unknown" }
          ],
          "segments": [
            { "speaker": "N", "text": "Im Café." },
            { "speaker": "S1", "text": "Guten Tag." }
          ]
        }
        """;

    private string _tempDir = null!;
    private AppSettings _settings = null!;
    private FakeDialogs _dialogs = null!;
    private FakeProvider _provider = null!;
    private JsonExerciseStore _store = null!;
    private AudioFixture _audio = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        var pdfPath = Path.Combine(_tempDir, "Lektion5.pdf");
        File.WriteAllText(pdfPath, "fake");

        _settings = AppSettings.CreateDefault();
        _settings.Credentials[LlmProvider.Anthropic].ApiKey = "key";
        _dialogs = new FakeDialogs { Pdf = pdfPath };
        _provider = new FakeProvider();
        _store = new JsonExerciseStore(Path.Combine(_tempDir, "exercises"));
        _audio = new AudioFixture(_tempDir, _store, _dialogs);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_tempDir, recursive: true);

    [Test]
    public void Start_DefaultModelIsSelected_LanguageIsNot()
    {
        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Languages.Select(l => l.Name), Is.EqualTo(new[] { "German", "English", "Russian" }));
            Assert.That(viewModel.SelectedLanguage, Is.Null);
            Assert.That(viewModel.SelectedModel!.Name, Is.EqualTo("Claude Opus 5.5"));
            Assert.That(viewModel.Models.Select(m => m.IsAvailable), Is.EqualTo(new[] { true, false }));
            Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Message, Is.Empty);
        });
    }

    [Test]
    public void Start_NoApiKey_TellsWhatToDo()
    {
        _settings = AppSettings.CreateDefault();

        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.SelectedModel, Is.Null);
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
            Assert.That(viewModel.Message, Does.Contain("Add an API key").And.Contain("settings.json"));
        });
    }

    [Test]
    public void GetText_NeedsFileLanguageAndModel()
    {
        var viewModel = CreateViewModel();
        var changes = 0;
        viewModel.GetTextCommand.CanExecuteChanged += (_, _) => changes++;

        viewModel.ChooseFileCommand.Execute(null);
        Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.False, "no language yet");

        viewModel.SelectedLanguage = viewModel.Languages[0];
        Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.True);

        viewModel.SelectedModel = viewModel.Models[1];
        Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.False, "the model is not available");
        Assert.That(changes, Is.EqualTo(3), "the button is updated after every change");
    }

    [Test]
    public void ChooseFile_Cancelled_KeepsFile()
    {
        var viewModel = CreateReadyViewModel();
        _dialogs.Pdf = null;

        viewModel.ChooseFileCommand.Execute(null);

        Assert.That(viewModel.FileName, Is.EqualTo("Lektion5.pdf"));
    }

    [Test]
    public async Task GetText_Success_ShowsTextBySpeaker()
    {
        var viewModel = CreateReadyViewModel();

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Lines, Is.EqualTo(new[] { new TextLine("", "Im Café."), new TextLine("Anna", "Guten Tag.") }));
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Success), viewModel.Message);
            Assert.That(viewModel.IsBusy, Is.False);
            Assert.That(_provider.LastRequest!.UserPrompt, Is.EqualTo("German"));
            Assert.That(_provider.LastRequest!.ModelId, Is.EqualTo("claude-opus-5-5"));
        });
    }

    [Test]
    public async Task GetText_LanguageNotInPdf_ShowsError()
    {
        _provider.Json = """{ "language": "other", "speakers": [], "segments": [] }""";
        var viewModel = CreateReadyViewModel();

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Message, Is.EqualTo("Lektion5.pdf has no German text."));
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
            Assert.That(viewModel.Lines, Is.Empty);
            Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.True, "the user can try again");
        });
    }

    [Test]
    public async Task GetText_AlreadyExists_No_OpensSavedTextWithoutModel()
    {
        var viewModel = CreateReadyViewModel();
        await viewModel.GetTextCommand.ExecuteAsync(null);
        _dialogs.Answer = false;

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(_dialogs.Question, Does.Contain("German text of Lektion5.pdf already exists"));
            Assert.That(_provider.Calls, Is.EqualTo(1));
            Assert.That(viewModel.Lines, Has.Count.EqualTo(2));
            Assert.That(viewModel.Message, Does.StartWith("Opened the saved German text"));
        });
    }

    [Test]
    public async Task GetText_AlreadyExists_Yes_AsksModelAgain()
    {
        var viewModel = CreateReadyViewModel();
        await viewModel.GetTextCommand.ExecuteAsync(null);
        _provider.Json = AnswerJson.Replace("Guten Tag.", "Guten Abend.");
        _dialogs.Answer = true;

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.That(viewModel.Lines[1].Text, Is.EqualTo("Guten Abend."));
    }

    [Test]
    public async Task GetText_SavedFileIsDamaged_ShowsError()
    {
        var viewModel = CreateReadyViewModel();
        Directory.CreateDirectory(_store.Folder);
        File.WriteAllText(_store.GetPath("Lektion5.pdf", ExerciseLanguage.De), "{ not json");
        _dialogs.Answer = false;

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
            Assert.That(viewModel.Message, Does.Contain("can't be opened"));
        });
    }

    [Test]
    public async Task Cancel_StopsWithoutError()
    {
        _provider.NeverAnswers = true;
        var viewModel = CreateReadyViewModel();

        var running = viewModel.GetTextCommand.ExecuteAsync(null);
        await _provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsBusy, Is.True);
            Assert.That(viewModel.Message, Does.StartWith("Getting the German text of Lektion5.pdf"));
            Assert.That(viewModel.GetTextCancelCommand.CanExecute(null), Is.True);
        });

        viewModel.GetTextCancelCommand.Execute(null);
        await running.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsBusy, Is.False);
            Assert.That(viewModel.Message, Is.Empty);
            Assert.That(viewModel.FileName, Is.EqualTo("Lektion5.pdf"));
        });
    }

    [Test]
    public async Task ChangingLanguage_ClearsText()
    {
        var viewModel = CreateReadyViewModel();
        await viewModel.GetTextCommand.ExecuteAsync(null);

        viewModel.SelectedLanguage = viewModel.Languages[2];

        Assert.That(viewModel.Lines, Is.Empty);
        Assert.That(viewModel.Message, Is.Empty);
    }

    [Test]
    public async Task Refresh_ListsSavedExercises_NewestFirst()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        SaveExercise("Lektion2.pdf", ExerciseLanguage.Ru, 2);
        var viewModel = CreateViewModel();

        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);

        // The list shows the date in the short format of the PC, e.g. "17.12.2026" or "17-Dec-26".
        var date = viewModel.Exercises[0].Info.CreatedAt.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Exercises.Select(e => e.Name), Is.EqualTo(new[] { "Lektion2", "Lektion1" }));
            Assert.That(viewModel.Exercises[0].Details, Is.EqualTo($"Russian · {date}"));
            Assert.That(viewModel.SelectedExercise, Is.Null);
        });
    }

    [Test]
    public async Task SelectExercise_ShowsTextWithoutPdfOrModel()
    {
        _settings = AppSettings.CreateDefault();
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);

        viewModel.SelectedExercise = viewModel.Exercises[0];

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Lines.Select(l => l.Text), Is.EqualTo(new[] { "Text of Lektion1.pdf" }));
            Assert.That(viewModel.Message, Is.EqualTo("Opened the German text of Lektion1.pdf."));
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Success));
            Assert.That(_provider.Calls, Is.Zero);
        });
    }

    [Test]
    public async Task Refresh_KeepsSelection_AndAddsAndRemovesOthers()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var removed = SaveExercise("Lektion2.pdf", ExerciseLanguage.De, 2);
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[1];
        File.Delete(removed);
        SaveExercise("Lektion3.pdf", ExerciseLanguage.De, 3);

        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Exercises.Select(e => e.Name), Is.EqualTo(new[] { "Lektion3", "Lektion1" }));
            Assert.That(viewModel.SelectedExercise!.Name, Is.EqualTo("Lektion1"));
            Assert.That(viewModel.Lines, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Refresh_SelectedExerciseWasDeleted_ClosesIt()
    {
        var path = SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[0];
        File.Delete(path);

        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);

        Assert.That(viewModel.SelectedExercise, Is.Null);
        Assert.That(viewModel.Lines, Is.Empty);
    }

    [Test]
    public async Task Refresh_DamagedFile_IsLeftOut()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        File.WriteAllText(Path.Combine(_store.Folder, "damaged.de.json"), "{ not json");
        var viewModel = CreateViewModel();

        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);

        Assert.That(viewModel.Exercises, Has.Count.EqualTo(1));
        Assert.That(viewModel.Message, Is.Empty);
    }

    [Test]
    public async Task GetText_Success_SelectsTheNewExercise()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateReadyViewModel();

        await viewModel.GetTextCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Exercises, Has.Count.EqualTo(2));
            Assert.That(viewModel.SelectedExercise, Is.EqualTo(viewModel.Exercises[0]));
            Assert.That(viewModel.SelectedExercise!.Name, Is.EqualTo("Lektion5"));
            Assert.That(viewModel.Message, Does.Contain("is ready"));
        });
    }

    [Test]
    public async Task ChooseFile_ClosesTheSelectedExercise()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[0];

        viewModel.ChooseFileCommand.Execute(null);

        Assert.That(viewModel.SelectedExercise, Is.Null);
        Assert.That(viewModel.Lines, Is.Empty);
    }

    [Test]
    public async Task OpenExercise_OpensTheAudioColumn_AndClosingHidesIt()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        Assert.That(viewModel.Audio.IsOpen, Is.False);

        viewModel.SelectedExercise = viewModel.Exercises[0];
        Assert.That(viewModel.Audio.IsOpen, Is.True);
        Assert.That(viewModel.Audio.Speakers.Select(s => s.Name), Is.EqualTo(new[] { "Anna" }));

        viewModel.ChooseFileCommand.Execute(null);
        Assert.That(viewModel.Audio.IsOpen, Is.False);
    }

    [Test]
    public async Task AudioMessage_IsShownInTheWindow()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        _audio.Synthesizer.IsConfigured = false;
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[0];

        await viewModel.Audio.ListenCommand.ExecuteAsync(null);

        Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
        Assert.That(viewModel.Message, Does.Contain("Text-to-Speech key"));
    }

    [Test]
    public async Task WhileSavingAudio_TheExerciseCannotBeChanged()
    {
        SaveExercise("Lektion1.pdf", ExerciseLanguage.De, 1);
        var viewModel = CreateReadyViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[0];
        _audio.Writer.Wait = new TaskCompletionSource();

        var saving = viewModel.Audio.SaveAudioCommand.ExecuteAsync(null);
        Assert.That(viewModel.CanChangeExercise, Is.False);
        Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.False);

        _audio.Writer.Wait.SetResult();
        await saving.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.That(viewModel.CanChangeExercise, Is.True);
        Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.True);
    }

    private string SaveExercise(string sourcePdf, ExerciseLanguage language, int day) => _store.Save(new ExerciseDocument
    {
        SourcePdf = sourcePdf,
        Model = "test",
        Language = language,
        CreatedAt = new DateTimeOffset(2026, 6, day, 12, 0, 0, TimeSpan.Zero),
        Speakers = [new Speaker("S1", "Anna", Gender.Female)],
        Segments = [new Segment("S1", $"Text of {sourcePdf}")],
    });

    private MainViewModel CreateViewModel() => new(
        new PdfRecognitionService(
            _settings, new FakeInspector(), new FakePrompts(), new LlmProviderFactory(_provider), _store, TimeProvider.System),
        _store, _dialogs, _settings, _audio.ViewModel, NullLogger<MainViewModel>.Instance);

    private MainViewModel CreateReadyViewModel()
    {
        var viewModel = CreateViewModel();
        viewModel.ChooseFileCommand.Execute(null);
        viewModel.SelectedLanguage = viewModel.Languages[0];
        return viewModel;
    }

    internal sealed class FakeDialogs : IDialogService
    {
        public string? Pdf { get; set; }

        public bool Answer { get; set; }

        public string? Question { get; private set; }

        public string? ChoosePdf() => Pdf;

        public bool Confirm(string title, string question)
        {
            Question = question;
            return Answer;
        }
    }

    private sealed class FakeInspector : IPdfInspector
    {
        public int GetPageCount(string pdfPath) => 1;

        public int GetCharacterCount(string pdfPath) => 100;
    }

    private sealed class FakePrompts : IPromptStore
    {
        public PromptTemplate Load() => new() { System = ["x"], User = ["{Language}"] };
    }

    private sealed class FakeProvider : ILlmProvider
    {
        public LlmProvider Provider => LlmProvider.Anthropic;

        public string Json { get; set; } = AnswerJson;

        public bool NeverAnswers { get; set; }

        public int Calls { get; private set; }

        public LlmRequest? LastRequest { get; private set; }

        public TaskCompletionSource Started { get; } = new();

        public async Task<LlmResponse> RecognizeAsync(LlmRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastRequest = request;
            Started.TrySetResult();
            if (NeverAnswers)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return LlmResponse.FromJson(Json);
        }
    }
}
