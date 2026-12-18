# Pdf Files Player

A Windows application for language students. It turns a PDF into a text split by speaker and reads it aloud, sentence by sentence, with time to repeat. For German, English and Russian.

![Main window with an open exercise: the list of exercises, the text by speaker and the Audio panel](documentation/img/exercie-selected.png)

## For users

- [User guide](documentation/user-guide.md): install the application, get a text from a PDF, listen and save MP3 files

You need Windows 11 and your own API keys: Claude or Gemini for the text, and Google Cloud Text-to-Speech for the voices. These services can cost money.

## For developers

- [Architecture](documentation/architecture.md): how the parts fit together and why, with diagrams

Requirements: Windows, and the .NET 10 SDK.

```powershell
dotnet build
dotnet test
dotnet run --project src/RubyPdfPlayer.UI
```

The API keys are entered in **Settings** in the application.

| Project | Purpose |
|---|---|
| `src/RubyPdfPlayer.Core` | Shared classes: exercises, settings, limits |
| `src/RubyPdfPlayer.LLM.Client` | Sends a PDF to Claude or Gemini and checks the answer |
| `src/RubyPdfPlayer.Audio` | Splits the text into sentences, gives every speaker a voice and generates the audio |
| `src/RubyPdfPlayer.UI` | The application (WPF) |

Each project has its unit tests in `tests/<project>.Tests`. The rules for working on the code are in [CLAUDE.md](CLAUDE.md).

### Create the installer

Install [Inno Setup](https://jrsoftware.org/isinfo.php) 6.3 or newer (free for non-commercial use), then run:

```powershell
powershell -ExecutionPolicy Bypass -File installer/build.ps1
```

It runs the tests and creates `installer/output/PdfFilesPlayer-<version>-Setup.exe`. The version is in `Directory.Build.props`.

## Limits

- A PDF has at most 3 pages and 10,000 characters, no password and no form fields
- The installer needs Windows 11, and is not signed
