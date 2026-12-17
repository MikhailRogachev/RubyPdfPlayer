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

/// <summary>The main window: choose a PDF, a language and a model, then get the text.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly PdfRecognitionService _recognition;
    private readonly IExerciseStore _exerciseStore;
    private readonly IDialogService _dialogs;
    private readonly ILogger<MainViewModel> _logger;

    public MainViewModel(
        PdfRecognitionService recognition,
        IExerciseStore exerciseStore,
        IDialogService dialogs,
        AppSettings settings,
        ILogger<MainViewModel> logger)
    {
        _recognition = recognition;
        _exerciseStore = exerciseStore;
        _dialogs = dialogs;
        _logger = logger;

        Languages = [.. Enum.GetValues<ExerciseLanguage>().Select(language => new LanguageOption(language))];
        Models = [.. settings.Models.Select(model => new ModelOption(model, settings.IsAvailable(model)))];
        SelectedModel = Models.FirstOrDefault(option => option.IsAvailable && option.Model.Id == settings.DefaultModel);

        if (!Models.Any(option => option.IsAvailable))
        {
            Show(MessageKind.Error,
                $"No model can be used yet. Add an API key to {AppFolders.SettingsFile}, then start the application again.");
        }
    }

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
    public partial bool IsBusy { get; private set; }

    /// <summary>While the model works, only Cancel can be used.</summary>
    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial IReadOnlyList<TextLine> Lines { get; private set; } = [];

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial MessageKind MessageKind { get; private set; }

    // The text on the right always belongs to the file and language on the left.
    partial void OnPdfPathChanged(string? value) => ClearResult();

    partial void OnSelectedLanguageChanged(LanguageOption? value) => ClearResult();

    [RelayCommand]
    private void ChooseFile()
    {
        if (_dialogs.ChoosePdf() is { } path)
        {
            PdfPath = path;
        }
    }

    private bool CanGetText() => PdfPath is not null && SelectedLanguage is not null && SelectedModel is { IsAvailable: true };

    [RelayCommand(CanExecute = nameof(CanGetText), IncludeCancelCommand = true)]
    private async Task GetTextAsync(CancellationToken cancellationToken)
    {
        var pdfPath = PdfPath!;
        var language = SelectedLanguage!.Language;
        var model = SelectedModel!.Model;

        ClearResult();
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
                    ShowExercise(result.JsonPath!, $"Opened the saved {language.ToDisplayName()} text of {FileName}.");
                    return;
                }
            }

            switch (result.Status)
            {
                case RecognitionStatus.Success:
                    ShowExercise(result.JsonPath!, result.Message);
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
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The exercise file {Path} can't be opened", jsonPath);
            Show(MessageKind.Error, $"The saved text can't be opened. File: {jsonPath}");
        }
    }

    private void ClearResult()
    {
        Lines = [];
        Show(MessageKind.Info, string.Empty);
    }

    private void Show(MessageKind kind, string message)
    {
        MessageKind = kind;
        Message = message;
    }
}
