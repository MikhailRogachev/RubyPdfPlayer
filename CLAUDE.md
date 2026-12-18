# Project: PDF-files player
## Project Description
This project is designed to assist language school students with listening comprehension exercises.

## Input limits
- A PDF file has at most 3 pages. Check the page count before uploading it to the LLM, and reject a longer file without calling the LLM
- The whole document has at most 10,000 characters, in all its languages together. Count them in the PDF before uploading it, and reject a longer document with an error: never truncate it silently. A scanned PDF has no text to count: there, check the LLM result
- Keep both values in one place in `RubyPdfPlayer.Core` and use them from there; never hard-code them elsewhere
- The LLM prompt states both limits too
- A PDF file must not be password-protected and must not contain form elements. Check both before uploading it to the LLM, and notify the user with the reason

## Settings
- All settings are in one file: `%USERPROFILE%\.rubypdfplayer\settings.json`, loaded when the application starts
- It holds the default model, the list of models the user can choose, and one API key per provider
- The Google Cloud Text-to-Speech key for the audio is in its own section: `speech.apiKey`. `credentials.Google` is only the Gemini key
- The user chooses the model in the UI. Claude Opus 5.5 is the default and is preselected
- `theme` is `System` (follows Windows, the default), `Light` or `Dark`. The user changes it in the settings window
- The user changes the default model, the API keys and the Gemini model ID in the settings window. Changes work without a restart: all services share one `AppSettings` instance, so read it when it is needed and never copy its values at the start
- Models for now: Claude Opus 5.5 (`claude-opus-5-5`, Anthropic) and Gemini 4 Hydrogen (`gemini-4-hydrogen`, Google). Never guess the ID of another model: check it in the documentation of the provider
- Each model has `maxOutputTokens` (default 32,000): the most tokens it may write, including its thinking. It is a technical limit and doesn't replace the 10,000-character limit
- API keys are encrypted in the file, as `encrypted:<text>`, with the data protection of Windows (`ISecretProtector`). Only the same Windows user on the same PC can read them. A plain key in the file works too and is encrypted at the next start
- If the keys can't be decrypted, for example because the file comes from another PC, tell the user to enter them again
- Never log, print or show a saved API key
- On first run the file is created with defaults. An existing file is never overwritten when it can't be parsed: report the error instead
- Tests never touch the real settings file: they use a temporary folder

## Language
- A PDF can have text in several languages, for example a German text with a Russian translation. The user must choose the language in the UI: German (`de`), English (`en`) or Russian (`ru`). There is no automatic detection and no default
- The exercise has only the text in the chosen language. Everything in other languages is left out, never translated
- If the PDF has no text in the chosen language: log it, stop, write no file and notify the user

## Logging
- Log files: `%USERPROFILE%\.rubypdfplayer\logs\log-<date>.txt`, one per day, the last 14 are kept. Set up with Serilog in `App.xaml.cs`
- The other projects log through `ILogger` only
- Never log API keys or the text of a PDF

## LLM client
`RubyPdfPlayer.LLM.Client` turns a PDF into an exercise JSON file for `RubyPdfPlayer.Audio`. Its architecture and rules are in `src/RubyPdfPlayer.LLM.Client/CLAUDE.md`: read that file before changing the project or calling it from the UI

## Exercise files
- Folder: `%USERPROFILE%\.rubypdfplayer\exercises\`, one `<pdf name>.<language>.json` per PDF and language, for example `Lektion5.de.json`
- The user can rename an exercise: only the optional `title` in the file changes. The file names always come from the PDF, so a PDF that was used before is still recognized
- The user can edit a saved exercise: text, the speaker of a line, names and gender. The 10,000 character limit applies here too. `IExerciseStore.Update` saves it to the same file
- Deleting an exercise moves it and its `.audio.json` to the Recycle Bin, after asking. The MP3 file stays
- The choices for the audio (voices, speed, pause, repeats, narrator) are in `<pdf name>.<language>.audio.json` next to the exercise file. It is written by `RubyPdfPlayer.Audio`
- The final audio is `%USERPROFILE%\.rubypdfplayer\audio\<pdf name>.<language>.mp3`. It is created only by **Save audio**; listening creates no file. The UI asks before replacing one
- A saved exercise is opened from the list in the window, without the PDF and without calling the LLM again. `IExerciseStore.List` finds them; `*.audio.json` files are not exercises
- The JSON model classes are in `RubyPdfPlayer.Core`, shared by `RubyPdfPlayer.LLM.Client` (writes) and `RubyPdfPlayer.Audio` (reads)
- If the JSON file for a PDF and language already exists, ask the user whether to overwrite it. `RubyPdfPlayer.LLM.Client` reports it; the UI asks
- On any failure (too many pages, too many characters, model unavailable, API error, invalid response), write no file and notify the user with the reason
- Format:
```json
{
  "sourcePdf": "Lektion5.pdf",
  "model": "claude-opus-5-5",
  "createdAt": "2026-12-15T10:00:00Z",
  "language": "de",
  "speakers": [
    { "id": "S1", "name": "Anna", "gender": "female" },
    { "id": "N", "name": "Narrator", "gender": "unknown" }
  ],
  "segments": [
    { "speaker": "N", "text": "Im Café." },
    { "speaker": "S1", "text": "Guten Tag, ich hätte gern einen Kaffee." }
  ]
}
```
- The file has only the fields shown above. Mark computed properties of the model classes with `[JsonIgnore]`
- `gender` is `female`, `male` or `unknown`. Narration and headings go to the narrator, who is not counted as a person
- A plain text (not a dialogue) has one speaker, or only the narrator

## Project structure
- `RubyPdfPlayer.Core`: contains base classes, common interfaces, constants, enumerators
- `RubyPdfPlayer.UI`: contains user interface. Its architecture and rules are in `src/RubyPdfPlayer.UI/CLAUDE.md`
- `RubyPdfPlayer.LLM.Client`: contains services to connect to AI LLM models, send request and receive responses
- `RubyPdfPlayer.Audio`: contains services to transform `RubyPdfPlayer.LLM.Client` responses to audio. Its architecture and rules are in `src/RubyPdfPlayer.Audio/CLAUDE.md`
- `RubyPdfPlayer.Core.Tests`: contains unit tests for `RubyPdfPlayer.Core`
- `RubyPdfPlayer.UI.Tests`: contains unit tests for `RubyPdfPlayer.UI`
- `RubyPdfPlayer.Audio.Tests`: contains unit tests for `RubyPdfPlayer.Audio`
- `RubyPdfPlayer.LLM.Client.Tests`: contains unit tests for `RubyPdfPlayer.LLM.Client`

## Technologies
- WPF
- MVVM with `CommunityToolkit.Mvvm`
- Dependency injection: `Microsoft.Extensions.DependencyInjection`. The container is built in `App.xaml.cs`; each project registers its own services in an `Add...` extension method
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.Core` and `RubyPdfPlayer.Core.Tests` (Core has no WPF dependency)
- `TargetFramework`: `net10.0-windows10.0.19041.0` for `RubyPdfPlayer.UI` and `RubyPdfPlayer.UI.Tests`
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.Audio` and `RubyPdfPlayer.Audio.Tests`
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.LLM.Client` and `RubyPdfPlayer.LLM.Client.Tests`
- C# only: `RubyPdfPlayer.LLM.Client` calls the LLM providers through their official C# SDKs (no Python)
- LLM models: Claude Opus 5.5 (Anthropic) and Gemini 4 Hydrogen (Google), configured in the settings file

## Projects Folders structure
```mermaid
treeView-beta
├── src/
│   ├── RubyPdfPlayer.Core
│   └── RubyPdfPlayer.Audio
│   └── RubyPdfPlayer.LLM.Client
│   └── RubyPdfPlayer.UI
├── tests/
│   ├── RubyPdfPlayer.Core.Tests
│   └── RubyPdfPlayer.Audio.Tests
│   └── RubyPdfPlayer.LLM.Client.Tests
│   └── RubyPdfPlayer.UI.Tests
```
## Dependencies
Project references:
- UI → Core 
- UI → Audio
- UI → LLM.Client
- Audio → Core
- LLM.Client → Core
- Core never references UI, Audio, LLM.Client.

## Commands
- Build: `dotnet build`
- Tests: `dotnet test`
- Formatting: `dotnet format`
- Installer: `powershell -ExecutionPolicy Bypass -File installer/build.ps1`

## Release
- The user sees the name "Pdf Files Player" (`AppInfo.Name`). The project, the namespaces and the data folder keep the name RubyPdfPlayer
- The version is only in `Directory.Build.props`. The window title and the installer take it from there
- `installer/build.ps1` runs the tests, publishes the application without .NET (`win-x64`) and creates `installer/output/PdfFilesPlayer-<version>-Setup.exe` with Inno Setup (`installer/PdfFilesPlayer.iss`, free for non-commercial use)
- The user builds the installer on the own PC and shares it with a Google Drive link. No GitHub release and no workflow: the project is public, and the installer is only for people with the link. Never commit the installer
- The installer:
  - Installs only for the current user, in English, German or Russian. A new text needs all three languages
  - Stops on Windows versions older than Windows 11 (build 22000)
  - If the .NET 10 Desktop Runtime is missing, offers to download it from Microsoft and install it. If the user says no or it fails, the installation stops
  - When uninstalling, asks whether to delete the data in `%USERPROFILE%\.rubypdfplayer`. The default is to keep it
- Never change the `AppId` in the `.iss` file, or an update is installed as a second application
- The icon is `src/RubyPdfPlayer.UI/app.svg` (source) and `app.ico` (16 to 256 pixels)

## Rules
- Do not modify or delete existing tests just to make them pass. If a test fails, fix the implementation code. If you believe the bug is in the test itself, ask first
- Never commit or push directly to `master`. Create a separate branch for each task
- Never push to `master` from another branch (such as `git push origin HEAD:master`), and never force-push any branch
- `.claude/settings.json` and `.claude/hooks/protect-master.ps1` enforce the Git rules. If they block a command, don't work around it: tell the user. Do not change these files without an explicit request
- Never read the real `%USERPROFILE%\.rubypdfplayer\settings.json`: it holds the user's API keys
- Run `dotnet test` before committing: all tests must pass
- Ask before creating any commit. Ask again before any push: approval to commit is not approval to push
- Do not install the GitHub CLI (`gh`)
- Merge changes into `master` only via pull request. The user opens the PR on GitHub: provide the compare link and a ready-to-paste PR description
- Commit messages and PR descriptions list every part of the change
  (code, tests, CLAUDE.md, CI), not only the main feature
- Do not change `global.json` without an explicit request
- Do not change the version in `Directory.Build.props` without an explicit request
- Do not modify `.github/workflows/` without an explicit request