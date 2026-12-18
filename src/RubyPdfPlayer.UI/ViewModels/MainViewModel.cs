using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;
using RubyPdfPlayer.UI.Services;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>
/// The main window: open a saved exercise, or choose a PDF, a language and a model and get the text.
/// Saved exercises can be edited, renamed and deleted.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly PdfRecognitionService _recognition;
    private readonly IExerciseStore _exerciseStore;
    private readonly IAudioSettingsStore _audioSettingsStore;
    private readonly IDialogService _dialogs;
    private readonly IRecycleBin _recycleBin;
    private readonly IFileExplorer _explorer;
    private readonly ISettingsDialog _settingsDialog;
    private readonly AppSettings _settings;
    private readonly ILogger<MainViewModel> _logger;
    private readonly HashSet<string> _reportedFiles = [];
    private int _lastRefresh;
    private bool _keepText;

    public MainViewModel(
        PdfRecognitionService recognition,
        IExerciseStore exerciseStore,
        IAudioSettingsStore audioSettingsStore,
        IDialogService dialogs,
        IRecycleBin recycleBin,
        IFileExplorer explorer,
        ISettingsDialog settingsDialog,
        AppSettings settings,
        AudioViewModel audio,
        ILogger<MainViewModel> logger)
    {
        _recognition = recognition;
        _exerciseStore = exerciseStore;
        _audioSettingsStore = audioSettingsStore;
        _dialogs = dialogs;
        _recycleBin = recycleBin;
        _explorer = explorer;
        _settingsDialog = settingsDialog;
        _settings = settings;
        _logger = logger;

        Audio = audio;
        Audio.MessageChanged += Show;
        Audio.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AudioViewModel.IsSaving))
            {
                UpdateCommands();
            }
            else if (e.PropertyName == nameof(AudioViewModel.CurrentSentence))
            {
                HighlightSentence();
            }
        };

        Languages = [.. Enum.GetValues<ExerciseLanguage>().Select(language => new LanguageOption(language))];
        Models = CreateModels();
        SelectedModel = FindDefaultModel();

        if (settings.HasUnreadableKeys)
        {
            Show(MessageKind.Error,
                "The saved API keys can't be read: they belong to another PC or another Windows user. Enter them again in the settings.");
        }
        else if (!HasModel)
        {
            Show(MessageKind.Error, "No model can be used yet. Add an API key in the settings.");
        }
    }

    /// <summary>The title of the window, for example "Pdf Files Player (1.0.0)".</summary>
    public string Title { get; } = $"{AppInfo.Name} ({AppInfo.Version})";

    /// <summary>The Audio column for the open exercise.</summary>
    public AudioViewModel Audio { get; }

    /// <summary>The saved exercises, newest first.</summary>
    public ObservableCollection<ExerciseOption> Exercises { get; } = [];

    /// <summary>The exercise whose text is shown. Selecting one opens it, without the PDF or a model.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExercise))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    public partial ExerciseOption? SelectedExercise { get; set; }

    public bool HasExercise => SelectedExercise is not null;

    public IReadOnlyList<LanguageOption> Languages { get; }

    [ObservableProperty]
    public partial IReadOnlyList<ModelOption> Models { get; private set; }

    private bool HasModel => Models.Any(option => option.IsAvailable);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileName))]
    [NotifyCanExecuteChangedFor(nameof(GetTextCommand))]
    public partial string? PdfPath { get; private set; }

    public string FileName => PdfPath is null ? "No file chosen" : Path.GetFileName(PdfPath);

    /// <summary>The language of the text to get. The user must choose it: nothing is preselected.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GetTextCommand))]
    public partial LanguageOption? SelectedLanguage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GetTextCommand))]
    public partial ModelOption? SelectedModel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    /// <summary>While the model works, only Cancel can be used.</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>Opening another exercise would stop saving the audio file or lose the changes in the editor, so it has to wait.</summary>
    public bool CanChangeExercise => IsIdle && !Audio.IsSaving && !IsEditing;

    /// <summary>The changes of the user to the open exercise, or <c>null</c> when it is only shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    [NotifyPropertyChangedFor(nameof(IsReading))]
    public partial ExerciseEditor? Editor { get; private set; }

    public bool IsEditing => Editor is not null;

    public bool IsReading => !IsEditing;

    [ObservableProperty]
    public partial IReadOnlyList<TextLine> Lines { get; private set; } = [];

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial MessageKind MessageKind { get; private set; }

    partial void OnIsBusyChanged(bool value) => UpdateCommands();

    partial void OnEditorChanged(ExerciseEditor? value) => UpdateCommands();

    /// <summary>Most of the window is locked while a text is fetched, edited, or saved as audio.</summary>
    private void UpdateCommands()
    {
        OnPropertyChanged(nameof(CanChangeExercise));
        GetTextCommand.NotifyCanExecuteChanged();
        RefreshExercisesCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        OpenSettingsCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedExerciseChanged(ExerciseOption? value)
    {
        if (_keepText)
        {
            return;
        }

        if (value is null)
        {
            ClearResult();
        }
        else
        {
            ShowExercise(value.Info.JsonPath, $"Opened the {value.Info.Language.ToDisplayName()} text of {value.Info.SourcePdf}.");
        }
    }

    // A new file or language is the start of a new text, so the old one must not stay next to it.
    partial void OnPdfPathChanged(string? value) => CloseExercise();

    partial void OnSelectedLanguageChanged(LanguageOption? value) => CloseExercise();

    /// <summary>Reads the exercises folder again. The window calls it whenever the user comes back to it.</summary>
    private IReadOnlyList<ModelOption> CreateModels() => [.. _settings.Models.Select(model => ModelOption.Create(model, _settings))];

    private ModelOption? FindDefaultModel() =>
        Models.FirstOrDefault(option => option.IsAvailable && option.Model.Id == _settings.DefaultModel);

    /// <summary>Offers the settings at the start when a key is missing. The window calls it once, when it is visible.</summary>
    [RelayCommand]
    private void Start()
    {
        if ((_settings.HasUnreadableKeys || !HasModel) && _dialogs.Confirm("Add your API keys", $"{Message}\n\nOpen the settings now?"))
        {
            OpenSettings();
        }
    }

    /// <summary>The new settings work at once. The open exercise stays open.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeExercise))]
    private void OpenSettings()
    {
        bool saved;
        try
        {
            saved = _settingsDialog.Show();
        }
        catch (SettingsException ex)
        {
            _logger.LogError(ex, "The settings can't be opened");
            Show(MessageKind.Error, $"{ex.Message} File: {ex.FilePath}");
            return;
        }

        if (!saved)
        {
            return;
        }

        // The model the user has chosen stays chosen, also with a new ID.
        var chosen = SelectedModel?.Model;
        Models = CreateModels();
        SelectedModel = Models.FirstOrDefault(option => option.IsAvailable
                && option.Model.Provider == chosen?.Provider && option.Model.DisplayName == chosen.DisplayName)
            ?? FindDefaultModel();
        Show(HasModel ? MessageKind.Success : MessageKind.Error,
            HasModel ? "The settings are saved." : "The settings are saved, but no model can be used without an API key.");
    }

    private bool CanRefresh => IsIdle && !IsEditing;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshExercisesAsync()
    {
        var refresh = ++_lastRefresh;
        ExerciseList list;
        try
        {
            list = await Task.Run(_exerciseStore.List);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The exercises folder can't be read");
            Show(MessageKind.Error, "The saved exercises can't be listed. The log file has the details.");
            return;
        }

        // A newer refresh has started in the meantime: its result is the right one.
        if (refresh != _lastRefresh)
        {
            return;
        }

        foreach (var path in list.UnreadableFiles.Where(_reportedFiles.Add))
        {
            _logger.LogWarning("{Path} is not a readable exercise. It is not in the list", path);
        }

        Update([.. list.Exercises.Select(info => new ExerciseOption(info))]);
    }

    /// <summary>Changes only what is different, so the selection and the scroll position stay.</summary>
    private void Update(List<ExerciseOption> options)
    {
        var selected = SelectedExercise is { } old ? options.Find(old.HasSameText) : null;
        if (selected is null)
        {
            SelectedExercise = null;
        }

        // A new name replaces the entry in the list. The text stays open and the audio goes on.
        _keepText = true;
        try
        {
            UpdateList(options);
            SelectedExercise = selected;
        }
        finally
        {
            _keepText = false;
        }
    }

    private void UpdateList(List<ExerciseOption> options)
    {
        foreach (var removed in Exercises.Except(options).ToList())
        {
            Exercises.Remove(removed);
        }

        for (var i = 0; i < options.Count; i++)
        {
            if (i == Exercises.Count || Exercises[i] != options[i])
            {
                Exercises.Insert(i, options[i]);
            }
        }
    }

    private bool CanEdit => CanChangeExercise && SelectedExercise is not null;

    /// <summary>Opens the editor for the open exercise. The audio stops.</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Edit()
    {
        var path = SelectedExercise!.Info.JsonPath;
        if (Load(path) is { } exercise)
        {
            Audio.Close();
            Show(MessageKind.Info, string.Empty);
            Editor = new ExerciseEditor(path, exercise);
        }
    }

    [RelayCommand]
    private void SaveEdit()
    {
        if (Editor is not { } editor)
        {
            return;
        }

        if (editor.Build(out var error) is not { } exercise)
        {
            Show(MessageKind.Error, error);
            return;
        }

        try
        {
            _exerciseStore.Update(editor.JsonPath, exercise);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The changes to {Path} can't be saved", editor.JsonPath);
            Show(MessageKind.Error, $"The changes can't be saved: {ex.Message}");
            return;
        }

        _audioSettingsStore.ForgetUnfittingVoices(exercise, editor.SpeakersWithNewGender);
        Editor = null;
        ShowExercise(editor.JsonPath, "The changes are saved.");
    }

    [RelayCommand]
    private void CancelEdit()
    {
        if (Editor is { } editor && CanClose())
        {
            Editor = null;
            ShowExercise(editor.JsonPath, string.Empty);
        }
    }

    /// <summary>Asks before changes in the editor are lost. The window calls it too, before it closes.</summary>
    public bool CanClose() => Editor is not { HasChanges: true }
        || _dialogs.Confirm("Discard your changes?", "Your changes to the text are not saved. Discard them?");

    /// <summary>Changes only the name in the list. The files keep the name of the PDF, so the PDF is still recognized.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeExercise))]
    private async Task RenameAsync(ExerciseOption? option)
    {
        if (option is null || _dialogs.AskText("Rename exercise", "_Name in the list", option.Name) is not { } name)
        {
            return;
        }

        name = name.Trim();
        var title = name.Length == 0 || name == option.PdfName ? null : name;
        if (title == option.Info.Title || Load(option.Info.JsonPath) is not { } exercise)
        {
            return;
        }

        try
        {
            exercise.Title = title;
            _exerciseStore.Update(option.Info.JsonPath, exercise);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "{Path} can't be renamed", option.Info.JsonPath);
            Show(MessageKind.Error, $"The new name can't be saved: {ex.Message}");
            return;
        }

        await RefreshExercisesAsync();
    }

    /// <summary>Opens the exercises folder with the file of the exercise selected.</summary>
    [RelayCommand]
    private async Task ShowInFolderAsync(ExerciseOption? option)
    {
        if (option is null)
        {
            return;
        }

        var path = option.Info.JsonPath;
        if (!File.Exists(path))
        {
            // Deleted or moved outside the application: the list is out of date.
            await RefreshExercisesAsync();
            Show(MessageKind.Error, $"The file of \"{option.Name}\" was deleted or moved.");
        }
        else if (!_explorer.ShowFile(path))
        {
            Show(MessageKind.Error, $"The folder can't be opened. The file is {path}");
        }
    }

    /// <summary>Moves the exercise and its audio choices to the Recycle Bin. The MP3 file stays.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeExercise))]
    private async Task DeleteAsync(ExerciseOption? option)
    {
        if (option is null || !_dialogs.Confirm("Delete the exercise?",
            $"Move \"{option.Name}\" ({option.Info.Language.ToDisplayName()}) to the Recycle Bin? A saved MP3 file stays in its folder."))
        {
            return;
        }

        if (option == SelectedExercise)
        {
            SelectedExercise = null;
        }

        try
        {
            _recycleBin.Delete(option.Info.JsonPath);
            _recycleBin.Delete(_audioSettingsStore.GetPath(option.Info.SourcePdf, option.Info.Language));
            Show(MessageKind.Success, $"\"{option.Name}\" is in the Recycle Bin.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "{Path} can't be deleted", option.Info.JsonPath);
            Show(MessageKind.Error, $"The exercise can't be deleted: {ex.Message}");
        }

        await RefreshExercisesAsync();
    }

    [RelayCommand]
    private void ChooseFile()
    {
        if (_dialogs.ChoosePdf() is { } path)
        {
            PdfPath = path;
        }
    }

    private bool CanGetText() =>
        !Audio.IsSaving && !IsEditing && PdfPath is not null && SelectedLanguage is not null && SelectedModel is { IsAvailable: true };

    [RelayCommand(CanExecute = nameof(CanGetText), IncludeCancelCommand = true)]
    private async Task GetTextAsync(CancellationToken cancellationToken)
    {
        var pdfPath = PdfPath!;
        var language = SelectedLanguage!.Language;
        var model = SelectedModel!.Model;

        CloseExercise();
        IsBusy = true;
        try
        {
            Show(MessageKind.Info, $"Getting the {language.ToDisplayName()} text of {FileName}. This can take a few minutes.");

            var result = await RecognizeAsync(overwrite: false);
            if (result.Status == RecognitionStatus.AlreadyExists)
            {
                if (_dialogs.Confirm("Replace the text?", result.Message))
                {
                    result = await RecognizeAsync(overwrite: true);
                }
                else
                {
                    await SelectExerciseAsync(result.JsonPath!, $"Opened the saved {language.ToDisplayName()} text of {FileName}.");
                    return;
                }
            }

            switch (result.Status)
            {
                case RecognitionStatus.Success:
                    await SelectExerciseAsync(result.JsonPath!, result.Message);
                    break;
                case RecognitionStatus.Cancelled:
                    ClearResult();
                    break;
                default:
                    Show(MessageKind.Error, result.Message);
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }

        // In the background: reading the PDF would block the window.
        Task<RecognitionResult> RecognizeAsync(bool overwrite) => Task.Run(
            () => _recognition.ProcessAsync(pdfPath, language, model, overwrite, cancellationToken), CancellationToken.None);
    }

    /// <summary>Selects an exercise that was just saved or found, so the list and the text belong together.</summary>
    private async Task SelectExerciseAsync(string jsonPath, string message)
    {
        await RefreshExercisesAsync();
        SelectedExercise = Exercises.FirstOrDefault(
            option => string.Equals(option.Info.JsonPath, jsonPath, StringComparison.OrdinalIgnoreCase));

        // Selecting has opened it already. A damaged file is not in the list: opening it shows the error.
        if (SelectedExercise is null)
        {
            ShowExercise(jsonPath, message);
        }
        else if (MessageKind == MessageKind.Success)
        {
            Show(MessageKind.Success, message);
        }
    }

    private void ShowExercise(string jsonPath, string message)
    {
        if (Load(jsonPath) is not { } exercise)
        {
            Lines = [];
            Audio.Close();
            return;
        }

        var names = exercise.Speakers
            .Where(speaker => !speaker.IsNarrator)
            .DistinctBy(speaker => speaker.Id)
            .ToDictionary(speaker => speaker.Id, speaker => speaker.Name);
        var sentences = AudioService.GetSentences(exercise).ToLookup(sentence => sentence.SegmentIndex);

        Lines = [.. exercise.Segments.Select((segment, index) =>
            new TextLine(names.GetValueOrDefault(segment.Speaker, string.Empty), segment.Text)
            {
                Sentences = sentences.Contains(index)
                    ? [.. sentences[index].Select(sentence => new TextSentence(sentence, sentence.Text))]
                    : [new TextSentence(null, segment.Text)],
            })];
        Show(MessageKind.Success, message);
        Audio.Open(exercise);
    }

    /// <summary>Loads an exercise. A failure is logged and shown, and returns <c>null</c>.</summary>
    private ExerciseDocument? Load(string jsonPath)
    {
        try
        {
            return _exerciseStore.Load(jsonPath);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The exercise file {Path} can't be opened", jsonPath);
            Show(MessageKind.Error, $"The saved text can't be opened. File: {jsonPath}");
            return null;
        }
    }

    private void HighlightSentence()
    {
        foreach (var sentence in Lines.SelectMany(line => line.Sentences))
        {
            sentence.IsCurrent = sentence.Sentence is { } current && current.Index == Audio.CurrentSentence;
        }
    }

    private void CloseExercise()
    {
        SelectedExercise = null;
        ClearResult();
    }

    private void ClearResult()
    {
        Audio.Close();
        Lines = [];
        Show(MessageKind.Info, string.Empty);
    }

    private void Show(MessageKind kind, string message)
    {
        MessageKind = kind;
        Message = message;
    }
}
