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
    private FakeRecycleBin _recycleBin = null!;
    private FakeSettingsDialog _settingsDialog = null!;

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
        _recycleBin = new FakeRecycleBin();
        _settingsDialog = new FakeSettingsDialog();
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
            Assert.That(viewModel.Message, Does.Contain("Add an API key in the settings"));
        });
    }

    [Test]
    public void Title_HasNameAndVersion()
    {
        Assert.That(CreateViewModel().Title, Does.Match(@"^Pdf Files Player \(\d+\.\d+\.\d+\)$"));
    }

    [Test]
    public void ModelList_TellsWhyAModelIsNotAvailable()
    {
        _settings.Credentials[LlmProvider.Anthropic].ApiKey = "";
        _settings.Models[1] = _settings.Models[1] with { Id = "" };

        Assert.That(CreateViewModel().Models.Select(m => m.Name),
            Is.EqualTo(new[] { "Claude Opus 5.5 (no API key)", "Gemini 4 Hydrogen (no model ID)" }));
    }

    [Test]
    public void Settings_Saved_NewKeyWorksAtOnce()
    {
        var viewModel = CreateReadyViewModel();
        _settingsDialog.Saves = () => _settings.Credentials[LlmProvider.Google].ApiKey = "gemini";

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Models.Select(m => m.IsAvailable), Is.All.True);
            Assert.That(viewModel.SelectedModel!.Name, Is.EqualTo("Claude Opus 5.5"), "the choice of the user stays");
            Assert.That(viewModel.GetTextCommand.CanExecute(null), Is.True);
            Assert.That(viewModel.Message, Is.EqualTo("The settings are saved."));
        });

        viewModel.SelectedModel = viewModel.Models[1];
        _settingsDialog.Saves = () => _settings.Models[1] = _settings.Models[1] with { Id = "gemini-new" };
        viewModel.OpenSettingsCommand.Execute(null);
        Assert.That(viewModel.SelectedModel!.Model.Id, Is.EqualTo("gemini-new"));

        _settingsDialog.Saves = () => _settings.Credentials[LlmProvider.Google].ApiKey = "";
        viewModel.OpenSettingsCommand.Execute(null);
        Assert.That(viewModel.SelectedModel!.Name, Is.EqualTo("Claude Opus 5.5"), "the default model replaces it");
    }

    [Test]
    public void Settings_CancelledOrDamaged_ChangesNothing()
    {
        var viewModel = CreateReadyViewModel();
        var models = viewModel.Models;

        viewModel.OpenSettingsCommand.Execute(null);
        Assert.That(viewModel.Message, Is.Empty);

        _settingsDialog.Error = new SettingsException("The settings file is not valid.", "settings.json");
        viewModel.OpenSettingsCommand.Execute(null);
        Assert.That(viewModel.Message, Does.Contain("not valid"));
        Assert.That(viewModel.Models, Is.SameAs(models));
    }

    [TestCase(true, true, 0)]
    [TestCase(false, true, 1)]
    [TestCase(false, false, 0)]
    public void Start_OffersTheSettingsOnlyWithoutAKey(bool hasKey, bool answer, int shown)
    {
        _settings.Credentials[LlmProvider.Anthropic].ApiKey = hasKey ? "key" : "";
        _dialogs.Answer = answer;

        CreateViewModel().StartCommand.Execute(null);

        Assert.That(_settingsDialog.Shown, Is.EqualTo(shown));
        Assert.That(_dialogs.Question is null, Is.EqualTo(hasKey));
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

    [Test]
    public async Task Text_IsSplitIntoSentences_AndTheCurrentOneIsHighlighted()
    {
        var viewModel = await OpenDialogueAsync();
        Assert.That(viewModel.Lines.Select(l => l.Sentences.Select(s => s.Text)), Is.EqualTo(new[]
        {
            new[] { "Guten Tag.", "Wie geht es dir?" },
            new[] { "Gut." },
            new[] { "…" },
        }));
        Assert.That(viewModel.Lines[2].Sentences[0].Sentence, Is.Null, "there is nothing to play");

        await viewModel.Audio.PlaySentenceCommand.ExecuteAsync(viewModel.Lines[1].Sentences[0]);

        Assert.That(viewModel.Lines.SelectMany(l => l.Sentences).Select(s => s.IsCurrent), Is.EqualTo(new[] { false, false, true, false }));
    }

    [Test]
    public async Task Edit_Save_ChangesTheExercise()
    {
        var viewModel = await OpenDialogueAsync();
        viewModel.EditCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsEditing, Is.True);
            Assert.That(viewModel.Audio.IsOpen, Is.False);
            Assert.That(viewModel.CanChangeExercise, Is.False);
            Assert.That(viewModel.RefreshExercisesCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.DeleteCommand.CanExecute(viewModel.SelectedExercise), Is.False);
            Assert.That(viewModel.Editor!.People.Select(p => p.Name), Is.EqualTo(new[] { "Anna", "Tom" }));
        });

        var editor = viewModel.Editor!;
        editor.People[1].Name = "Tim";
        editor.Lines[0].Text = "Guten Abend.";
        editor.Lines[1].Speaker = editor.AllSpeakers[^1];
        editor.Lines[2].Text = " ";
        viewModel.SaveEditCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsEditing, Is.False);
            Assert.That(viewModel.Message, Is.EqualTo("The changes are saved."));
            Assert.That(viewModel.Lines, Is.EqualTo(new[] { new TextLine("Anna", "Guten Abend."), new TextLine("", "Gut.") }));
            Assert.That(viewModel.Audio.IsOpen, Is.True);
            var saved = _store.Load(viewModel.SelectedExercise!.Info.JsonPath);
            Assert.That(saved.Speakers.Select(s => (s.Id, s.Name)), Is.EqualTo(new[] { ("S1", "Anna"), ("S2", "Tim"), ("N", "Narrator") }));
        });
    }

    [Test]
    public async Task Edit_Gender_GivesAFittingVoice_AndKeepsTheOthers()
    {
        var viewModel = await OpenDialogueAsync(Gender.Unknown);
        viewModel.Audio.Speed = 0.8;
        var before = viewModel.Audio.Speakers.Select(s => s.Voice!).ToList();
        var wrong = before[1].Gender == Gender.Male ? Gender.Female : Gender.Male;

        viewModel.EditCommand.Execute(null);
        viewModel.Editor!.People[1].Gender = wrong;
        viewModel.SaveEditCommand.Execute(null);

        Assert.That(viewModel.Audio.Speakers[0].Voice, Is.EqualTo(before[0]));
        Assert.That(viewModel.Audio.Speakers[1].Voice!.Gender, Is.EqualTo(wrong));
        Assert.That(viewModel.Audio.Speed, Is.EqualTo(0.8));
    }

    [TestCase("name", "name for every speaker")]
    [TestCase("empty", "at least one line")]
    [TestCase("long", "The limit is 10000")]
    public async Task Edit_NotValid_StaysOpenAndSavesNothing(string problem, string expected)
    {
        var viewModel = await OpenDialogueAsync();
        viewModel.EditCommand.Execute(null);
        var editor = viewModel.Editor!;
        switch (problem)
        {
            case "name": editor.People[0].Name = " "; break;
            case "empty": editor.Lines.ToList().ForEach(line => line.Text = ""); break;
            default: editor.Lines[0].Text = new string('a', 10_001); break;
        }

        viewModel.SaveEditCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsEditing, Is.True);
            Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
            Assert.That(viewModel.Message, Does.Contain(expected));
            Assert.That(_store.Load(editor.JsonPath).Segments[0].Text, Is.EqualTo("Guten Tag. Wie geht es dir?"));
        });
    }

    [Test]
    public async Task Edit_Cancel_AsksOnlyWhenSomethingChanged()
    {
        var viewModel = await OpenDialogueAsync();
        viewModel.EditCommand.Execute(null);
        viewModel.CancelEditCommand.Execute(null);
        Assert.That(viewModel.IsEditing, Is.False);
        Assert.That(_dialogs.Question, Is.Null);

        viewModel.EditCommand.Execute(null);
        viewModel.Editor!.Lines[0].Text = "Other";
        _dialogs.Answer = false;
        viewModel.CancelEditCommand.Execute(null);
        Assert.That(viewModel.IsEditing, Is.True, "the user goes on editing");
        Assert.That(viewModel.CanClose(), Is.False);

        _dialogs.Answer = true;
        viewModel.CancelEditCommand.Execute(null);
        Assert.That(viewModel.IsEditing, Is.False);
        Assert.That(viewModel.Lines[0].Text, Is.EqualTo("Guten Tag. Wie geht es dir?"));
        Assert.That(viewModel.Audio.IsOpen, Is.True);
    }

    [Test]
    public async Task Rename_ChangesOnlyTheNameInTheList_AndKeepsTheTextOpen()
    {
        var viewModel = await OpenDialogueAsync();
        var path = viewModel.SelectedExercise!.Info.JsonPath;
        var lines = viewModel.Lines;
        _dialogs.Text = " Begrüßung ";

        await viewModel.RenameCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.Multiple(() =>
        {
            Assert.That(_dialogs.OfferedText, Is.EqualTo("Lektion1"));
            Assert.That(viewModel.Exercises.Select(e => e.Name), Is.EqualTo(new[] { "Begrüßung" }));
            Assert.That(viewModel.SelectedExercise, Is.EqualTo(viewModel.Exercises[0]));
            Assert.That(viewModel.SelectedExercise!.Info.JsonPath, Is.EqualTo(path));
            Assert.That(viewModel.Lines, Is.SameAs(lines));
            Assert.That(viewModel.Audio.IsOpen, Is.True);
        });

        _dialogs.Text = "";
        await viewModel.RenameCommand.ExecuteAsync(viewModel.SelectedExercise);
        Assert.That(viewModel.SelectedExercise!.Name, Is.EqualTo("Lektion1"), "without a name, the PDF name is back");
    }

    [Test]
    public async Task Rename_Cancelled_ChangesNothing()
    {
        var viewModel = await OpenDialogueAsync();

        await viewModel.RenameCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.That(viewModel.SelectedExercise!.Info.Title, Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ShowInFolder_SelectsTheExerciseFile(bool explorerWorks)
    {
        var viewModel = await OpenDialogueAsync();
        var path = viewModel.SelectedExercise!.Info.JsonPath;
        _audio.Explorer.Works = explorerWorks;

        await viewModel.ShowInFolderCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.Multiple(() =>
        {
            Assert.That(_audio.Explorer.Shown, Is.EqualTo(new[] { path }));
            Assert.That(viewModel.MessageKind == MessageKind.Error, Is.EqualTo(!explorerWorks));
            Assert.That(viewModel.Audio.IsOpen, Is.True, "the exercise stays open");
        });
    }

    [Test]
    public async Task ShowInFolder_FileIsGone_ShowsErrorAndUpdatesTheList()
    {
        var viewModel = await OpenDialogueAsync();
        File.Delete(viewModel.SelectedExercise!.Info.JsonPath);

        await viewModel.ShowInFolderCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.Multiple(() =>
        {
            Assert.That(_audio.Explorer.Shown, Is.Empty);
            Assert.That(viewModel.Message, Does.Contain("deleted or moved"));
            Assert.That(viewModel.Exercises, Is.Empty);
        });
    }

    [Test]
    public async Task Delete_MovesExerciseAndChoicesToTheRecycleBin()
    {
        var viewModel = await OpenDialogueAsync();
        viewModel.Audio.Speed = 0.8;
        _dialogs.Answer = false;
        await viewModel.DeleteCommand.ExecuteAsync(viewModel.SelectedExercise);
        Assert.That(_recycleBin.Deleted, Is.Empty, "the user said no");

        _dialogs.Answer = true;
        await viewModel.DeleteCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.Multiple(() =>
        {
            Assert.That(_dialogs.Question, Does.Contain("Lektion1").And.Contain("MP3 file stays"));
            Assert.That(_recycleBin.Deleted, Is.EqualTo(new[] { "Lektion1.de.json", "Lektion1.de.audio.json" }));
            Assert.That(viewModel.Exercises, Is.Empty);
            Assert.That(viewModel.SelectedExercise, Is.Null);
            Assert.That(viewModel.Lines, Is.Empty);
            Assert.That(viewModel.Audio.IsOpen, Is.False);
            Assert.That(viewModel.Message, Does.Contain("Recycle Bin"));
        });
    }

    [Test]
    public async Task Delete_Fails_ShowsErrorAndKeepsTheExercise()
    {
        var viewModel = await OpenDialogueAsync();
        _dialogs.Answer = true;
        _recycleBin.Error = new IOException("The file is in use.");

        await viewModel.DeleteCommand.ExecuteAsync(viewModel.SelectedExercise);

        Assert.That(viewModel.MessageKind, Is.EqualTo(MessageKind.Error));
        Assert.That(viewModel.Message, Does.Contain("The file is in use."));
        Assert.That(viewModel.Exercises, Has.Count.EqualTo(1));
    }

    /// <summary>Opens an exercise with two speakers and a line without words.</summary>
    private async Task<MainViewModel> OpenDialogueAsync(Gender gender = Gender.Female)
    {
        _store.Save(new ExerciseDocument
        {
            SourcePdf = "Lektion1.pdf",
            Language = ExerciseLanguage.De,
            Speakers = [new Speaker("S1", "Anna", gender), new Speaker("S2", "Tom", gender)],
            Segments = [new Segment("S1", "Guten Tag. Wie geht es dir?"), new Segment("S2", "Gut."), new Segment("S1", "…")],
        });
        var viewModel = CreateViewModel();
        await viewModel.RefreshExercisesCommand.ExecuteAsync(null);
        viewModel.SelectedExercise = viewModel.Exercises[0];
        return viewModel;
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
        _store, _audio.Store, _dialogs, _recycleBin, _audio.Explorer, _settingsDialog, _settings, _audio.ViewModel, NullLogger<MainViewModel>.Instance);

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

        /// <summary>What the user enters, or <c>null</c> to cancel.</summary>
        public string? Text { get; set; }

        public string? OfferedText { get; private set; }

        public string? ChoosePdf() => Pdf;

        public string? AskText(string title, string label, string text)
        {
            OfferedText = text;
            return Text;
        }

        public bool Confirm(string title, string question)
        {
            Question = question;
            return Answer;
        }
    }

    private sealed class FakeRecycleBin : IRecycleBin
    {
        public List<string> Deleted { get; } = [];

        public Exception? Error { get; set; }

        public void Delete(string path)
        {
            if (Error is not null)
            {
                throw Error;
            }

            Deleted.Add(Path.GetFileName(path));
            File.Delete(path);
        }
    }

    private sealed class FakeSettingsDialog : ISettingsDialog
    {
        /// <summary>What the user changes before saving, or <c>null</c> to cancel.</summary>
        public Action? Saves { get; set; }

        public SettingsException? Error { get; set; }

        public int Shown { get; private set; }

        public bool Show()
        {
            Shown++;
            if (Error is not null)
            {
                throw Error;
            }

            Saves?.Invoke();
            return Saves is not null;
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

        public Task CheckAsync(string modelId, string apiKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
