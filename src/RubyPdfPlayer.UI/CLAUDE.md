# RubyPdfPlayer.UI

The WPF application: the user opens a PDF, gets its text from the LLM and listens to it. Project-wide rules are in the root `CLAUDE.md`. How a PDF is processed is in `src/RubyPdfPlayer.LLM.Client/CLAUDE.md`.

## Boundaries
- Shows data, asks the user questions and calls the other projects. No PDF, LLM or audio logic here
- For recognition, call only `PdfRecognitionService`. Never use the provider classes or SDKs. For checking keys in the settings, use `ILlmKeyChecker` and `ISpeechKeyChecker`
- For audio, call only `AudioService`, `VoiceAssigner` and `IAudioSettingsStore`. Never use the speech client. How sentences, voices and the cache work is in `src/RubyPdfPlayer.Audio/CLAUDE.md`
- Playing audio and encoding MP3 need Windows and are implemented here in `WindowsAudio`, with the media functions of Windows and without a package
- Don't repeat checks of the service (page limit, password, forms, characters): show its message instead

## Architecture
```mermaid
flowchart TD
    App["App.xaml.cs: settings, logging, DI container"] --> Window["MainWindow (view)"]
    Window -->|"data binding"| ViewModel["MainViewModel"]
    ViewModel --> Dialogs["IDialogService: open file, yes/no question"]
    Window -->|"data binding"| AudioViewModel["AudioViewModel"]
    ViewModel -->|"shows an exercise"| AudioViewModel
    AudioViewModel --> AudioService["AudioService (RubyPdfPlayer.Audio)"]
    AudioViewModel --> Player["WindowsAudio (IAudioPlayer, IMp3Writer)"]
    AudioViewModel --> AudioStore["IAudioSettingsStore: saved choices"]
    ViewModel --> Service["PdfRecognitionService"]
    ViewModel --> Store["IExerciseStore: list and load saved exercises"]
    ViewModel --> Settings["AppSettings: model list, default model"]
    ViewModel -->|"ISettingsDialog"| SettingsWindow["SettingsWindow (view)"]
    SettingsWindow -->|"data binding"| SettingsViewModel["SettingsViewModel"]
    SettingsViewModel --> SettingsStore["ISettingsStore: settings.json"]
    SettingsViewModel --> Checkers["ILlmKeyChecker, ISpeechKeyChecker"]
```

## MVVM rules
- Use `CommunityToolkit.Mvvm`: `[ObservableProperty]` on partial properties, `[RelayCommand]` on methods
- Logic is in view models. The code-behind of a view has only `InitializeComponent`, setting `DataContext` and passing window events to a command. The exception is `DialogService`, which shows the Windows dialogs
- View models use no WPF types such as `MessageBox`, `OpenFileDialog` or `Window`, so they can be tested. They ask through `IDialogService`
- Views and view models are registered in `CreateServices` in `App.xaml.cs` and get their dependencies through the constructor
- Never block the UI thread: call the service in the background with `await`, and pass a `CancellationToken`

## Window style
- The title of the main window is the name and version: "Pdf Files Player (1.0.0)" (`AppInfo`)
- All windows have the Windows 11 style that is part of WPF ("Fluent"), with the accent color of Windows. No UI package. `FluentThemeService` is the only class that uses `ThemeMode`: it is still experimental in .NET 10 (warning `WPF0001`), so check all windows again before moving to a newer .NET version
- Never write a fixed color. Use the brushes of the theme with `DynamicResource`, such as `TextFillColorSecondaryBrush`, so it is right in light, dark and high contrast. Check a new name in the source: `PresentationFramework.Fluent/Themes` in github.com/dotnet/wpf
- The shared parts are in `App.xaml`: `Card` (a panel), `Heading`, `Secondary`, `Caption` and `Icon`
- One main button per area has `AccentButtonStyle`: **Get text**, **Listen**/**Pause**, **Save** in a dialog or the editor
- Differences to the old style of WPF:
  - Buttons are aligned left: set `HorizontalAlignment="Stretch"` for a wide one
  - `AccentButtonStyle` shows the `_` of an access key: use `<AccessText>` as its content
  - An own style for a control needs `BasedOn="{StaticResource {x:Type ...}}"`, only in a window, not in `App.xaml`: there the theme isn't loaded yet
  - `Separator` uses its margin twice: use a `Card` or a `Border`
- Message boxes come from Windows and are always light

## Main window
The window has three columns, in the order the user needs them: open or get a text (left), the text (middle), audio (right).

The left column has two parts.

**Saved exercises**: the list of all exercises in the exercises folder, newest first, with name, language and date.
- Selecting one opens its text. It needs no PDF, no model and no API key, so it also works when no model is available
- The list is read again whenever the user comes back to the window. Change only what is different, so the selection stays
- Right-click menu: **Rename** (F2), **Show in folder** (opens the exercises folder with the JSON file selected) and **Delete** (Del). Renaming keeps the text open and the audio running. Deleting asks first and uses the Recycle Bin (`IRecycleBin`)
- Damaged files are left out and logged once. They must not stop the user
- A new text is added to the list and selected

**New from PDF**, from top to bottom:

1. **Choose file**: opens a file dialog for `*.pdf` and shows the file name
2. **Language**: German, English or Russian. Nothing is preselected: the user must choose
3. **Model**: the models from the settings. The default model is preselected; models where `IsAvailable` is false are shown with the reason, for example "Gemini 4 Hydrogen (no API key)", but can't be selected
4. **Get text**: enabled when a file, a language and an available model are chosen. While it runs, it becomes **Cancel** and the other controls are disabled

Below it, **Settings** opens the settings window. It is locked while a text is fetched, edited, or saved as audio.

The text in the middle always belongs to the selected exercise. Choosing another file or language clears the selection and the text, and hides the Audio column. The line at the bottom shows progress, success and errors.

## The text
- Each sentence can be clicked (`SentenceInlines`, style "SentenceStyle"). The current sentence is highlighted, and the text scrolls with it
- A click plays only this sentence, also one of the narrator. **Listen** then starts from it. After **Stop**, or at the end, it starts from the beginning
- **Edit** opens the editor (`ExerciseEditor`) in place of the text: name and gender of each speaker, and text and speaker of each line. Empty lines are removed when saving
- While editing, the Audio column is hidden and the left column is locked. Ask before unsaved changes are lost, also when the window closes
- Invalid changes are not saved: show the reason and keep the editor open

## Audio column
`AudioViewModel`. Appears when a text is shown, because only then the speakers are known. From top to bottom:

1. **One row per speaker**, in the order of the exercise: the name, a list of voices grouped into female and male, and a button that plays a sample. Every speaker already has a suggested voice
   - Choosing a voice that another speaker has swaps the two: update both rows
   - The narrator's row is shown only when **Include narrator** is checked
2. **Include narrator**: checkbox, off by default
3. **Audio speed**: slider from 0.5× to 1.5×, in steps of 0.1
4. **Time between sentences**: slider from 0 to 20 seconds, in steps of 1
5. **Repeat each sentence**: slider from 1× to 5×
6. **Listen**: plays the sentences one after the other. While they are played, the buttons are **Pause**/**Continue** and **Stop**; for anything else that runs, only **Stop**
7. **Save audio**: writes the final MP3 file. Ask before replacing an existing one
8. **Show in folder**: opens the folder with the MP3 file selected. Shown only when this exercise has an MP3 file

- Only one thing runs at a time: a sample stops the audio and the other way round. Start everything through `RunAsync`, which waits until the one before has ended
- While a file is saved, samples, other exercises and new texts are locked, so nothing stops it by accident. **Stop** still works
- After an audio was stopped, its late messages must not appear
- The choices are read again for every sentence: a change is heard from the next one, without stopping
- Say "sentence" in the window, not "phrase"
- Choices are saved as soon as the user changes them
- Show progress while sentences are generated, and errors in the line at the bottom

## Settings window
`SettingsViewModel`, opened through `ISettingsDialog`. It blocks the main window until it is closed.

```text
+-- Settings ------------------------------------------------+
| Appearance                                                 |
|   Colors         [ Follow Windows                      v ] |
| ---------------------------------------------------------- |
| Text from PDF                                              |
|   Default model  [ Claude Opus 5.5                     v ] |
| ---------------------------------------------------------- |
| Claude Opus 5.5                                            |
|   API key        ●●●●●●●●●●●●         [ Change ] [ Check ] |
|                  The key works.                            |
| ---------------------------------------------------------- |
| Gemini 4 Hydrogen                                          |
|   API key        [ new key          ] [ Keep old ] [Check] |
|   Model ID       [ gemini-4-hydrogen                     ] |
| ---------------------------------------------------------- |
| Voices                                                     |
| Google Cloud Text-to-Speech                                |
|   API key        ●●●●●●●●●●●●         [ Change ] [ Check ] |
|                                                            |
|                                      [ Cancel ]  [ Save ]  |
+------------------------------------------------------------+
```

- **Colors**: Follow Windows, Light or Dark. All windows change after **Save**
- A saved key is never shown: only dots. **Change** opens an empty field (`PasswordBox`) for a new key, **Keep old** goes back. Saving an empty field removes the key: the window says so under the field
- One section per provider, because the models of a provider share its key. The model ID can be changed only for Gemini
- **Check** asks the provider whether the key and the model ID work, also before saving. The result disappears when the key or the ID changes
- Nothing changes before **Save**. Then the file is written first, and after that `AppSettings.CopyFrom` changes the running application. If the file can't be written, the window stays open with the reason
- The window starts with the file as it is now, not with the values in memory, so changes made by hand are not lost
- After saving, the model list is created again and the chosen model stays chosen if it is still available
- At the start, if no model has a key or the saved keys can't be read, the application offers to open this window
- Display names, `maxOutputTokens` and new models are changed only in `settings.json`

## Results of `ProcessAsync`
| Status | What the UI does |
|---|---|
| `Success` | Refresh the list, select the new exercise and show its text by speaker |
| `AlreadyExists` | Ask whether to replace it. Yes: call again with `overwrite: true`. No: select the saved exercise, without calling the model |
| `Cancelled` | Return to the state before the start, without an error |
| Any other | Show `Message` as an error in the window. Keep the chosen file, language and model so the user can try again |

## Tests
- Test view models in `RubyPdfPlayer.UI.Tests` with fakes for `IDialogService`, the provider and the stores. Never open real windows or dialogs, and never call a real LLM API
