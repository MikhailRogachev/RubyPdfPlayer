using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;
using RubyPdfPlayer.UI.Services;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>
/// The main window: open a saved exercise, or choose a PDF, a language and a model and get the text.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly PdfRecognitionService _recognition;
    private readonly IExerciseStore _exerciseStore;
    private readonly IDialogService _dialogs;
    private readonly ILogger<MainViewModel> _logger;
    private readonly HashSet<string> _reportedFiles = [];
    private int _lastRefresh;

    public MainViewModel(
        PdfRecognitionService recognition,
        IExerciseStore exerciseStore,
        IDialogService dialogs,
        AppSettings settings,
        AudioViewModel audio,
        ILogger<MainViewModel> logger)
    {
        _recognition = recognition;
        _exerciseStore = exerciseStore;
        _dialogs = dialogs;
        _logger = logger;

        Audio = audio;
        Audio.MessageChanged += Show;
        Audio.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AudioViewModel.IsSaving))
            {
                OnPropertyChanged(nameof(CanChangeExercise));
                GetTextCommand.NotifyCanExecuteChanged();
            }
        };

        Languages = [.. Enum.GetValues<ExerciseLanguage>().Select(language => new LanguageOption(language))];
        Models = [.. settings.Models.Select(model => new ModelOption(model, settings.IsAvailable(model)))];
        SelectedModel = Models.FirstOrDefault(option => option.IsAvailable && option.Model.Id == settings.DefaultModel);

        if (!Models.Any(option => option.IsAvailable))
        {
            Show(MessageKind.Error,
                $"No model can be used yet. Add an API key to {AppFolders.SettingsFile}, then start the application again.");
        }
    }

    /// <summary>The Audio column for the open exercise.</summary>
    public AudioViewModel Audio { get; }

    /// <summary>The saved exercises, newest first.</summary>
    public ObservableCollection<ExerciseOption> Exercises { get; } = [];

    /// <summary>The exercise whose text is shown. Selecting one opens it, without the PDF or a model.</summary>
    [ObservableProperty]
    public partial ExerciseOption? SelectedExercise { get; set; }

    public IReadOnlyList<LanguageOption> Languages { get; }

    public IReadOnlyList<ModelOption> Models { get; }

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
    [NotifyPropertyChangedFor(nameof(CanChangeExercise))]
    [NotifyCanExecuteChangedFor(nameof(RefreshExercisesCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>While the model works, only Cancel can be used.</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>Opening another exercise would stop saving the audio file, so it has to wait.</summary>
    public bool CanChangeExercise => IsIdle && !Audio.IsSaving;

    [ObservableProperty]
    public partial IReadOnlyList<TextLine> Lines { get; private set; } = [];

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial MessageKind MessageKind { get; private set; }

    partial void OnSelectedExerciseChanged(ExerciseOption? value)
    {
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
    [RelayCommand(CanExecute = nameof(IsIdle))]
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
        if (SelectedExercise is { } selected && !options.Contains(selected))
        {
            SelectedExercise = null;
        }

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

    [RelayCommand]
    private void ChooseFile()
    {
        if (_dialogs.ChoosePdf() is { } path)
        {
            PdfPath = path;
        }
    }

    private bool CanGetText() => !Audio.IsSaving && PdfPath is not null && SelectedLanguage is not null && SelectedModel is { IsAvailable: true };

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
        try
        {
            var exercise = _exerciseStore.Load(jsonPath);
            var names = exercise.Speakers
                .Where(speaker => !speaker.IsNarrator)
                .DistinctBy(speaker => speaker.Id)
                .ToDictionary(speaker => speaker.Id, speaker => speaker.Name);

            Lines = [.. exercise.Segments.Select(segment =>
                new TextLine(names.GetValueOrDefault(segment.Speaker, string.Empty), segment.Text))];
            Show(MessageKind.Success, message);
            Audio.Open(exercise);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Lines = [];
            Audio.Close();
            _logger.LogError(ex, "The exercise file {Path} can't be opened", jsonPath);
            Show(MessageKind.Error, $"The saved text can't be opened. File: {jsonPath}");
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
