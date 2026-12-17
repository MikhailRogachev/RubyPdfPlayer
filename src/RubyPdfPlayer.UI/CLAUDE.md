# RubyPdfPlayer.UI

The WPF application: the user opens a PDF, gets its text from the LLM and, later, listens to it. Project-wide rules are in the root `CLAUDE.md`. How a PDF is processed is in `src/RubyPdfPlayer.LLM.Client/CLAUDE.md`.

## Boundaries
- Shows data, asks the user questions and calls the other projects. No PDF, LLM or audio logic here
- For recognition, call only `PdfRecognitionService`. Never use the provider classes or SDKs
- Don't repeat checks of the service (page limit, password, forms, characters): show its message instead

## Architecture
```mermaid
flowchart TD
    App["App.xaml.cs: settings, logging, DI container"] --> Window["MainWindow (view)"]
    Window -->|"data binding"| ViewModel["MainViewModel"]
    ViewModel --> Dialogs["IDialogService: open file, yes/no question"]
    ViewModel --> Service["PdfRecognitionService"]
    ViewModel --> Store["IExerciseStore: load the saved exercise"]
    ViewModel --> Settings["AppSettings: model list, default model"]
```

## MVVM rules
- Use `CommunityToolkit.Mvvm`: `[ObservableProperty]` on partial properties, `[RelayCommand]` on methods
- Logic is in view models. The code-behind of a view has only `InitializeComponent` and setting `DataContext`. The exception is `DialogService`, which shows the Windows dialogs
- View models use no WPF types such as `MessageBox`, `OpenFileDialog` or `Window`, so they can be tested. They ask through `IDialogService`
- Views and view models are registered in `CreateServices` in `App.xaml.cs` and get their dependencies through the constructor
- Never block the UI thread: call the service in the background with `await`, and pass a `CancellationToken`

## Main window
Controls are in a column on the left, from top to bottom in the order the user needs them. The result is on the right.

1. **Choose file**: opens a file dialog for `*.pdf` and shows the file name
2. **Language**: German, English or Russian. Nothing is preselected: the user must choose
3. **Model**: the models from the settings. The default model is preselected; models where `IsAvailable` is false are shown but can't be selected
4. **Get text**: enabled when a file, a language and an available model are chosen. While it runs, it becomes **Cancel** and the other controls are disabled

The text on the right always belongs to the file and language on the left: changing one of them clears it. The line at the bottom shows progress, success and errors.

## Results of `ProcessAsync`
| Status | What the UI does |
|---|---|
| `Success` | Load the exercise from `JsonPath` and show the text by speaker |
| `AlreadyExists` | Ask whether to replace it. Yes: call again with `overwrite: true`. No: show the saved exercise, without calling the model |
| `Cancelled` | Return to the state before the start, without an error |
| Any other | Show `Message` as an error in the window. Keep the chosen file, language and model so the user can try again |

## Tests
- Test view models in `RubyPdfPlayer.UI.Tests` with fakes for `IDialogService`, the provider and the stores. Never open real windows or dialogs, and never call a real LLM API
