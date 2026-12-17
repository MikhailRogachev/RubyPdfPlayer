<!--
TEMPLATE: documentation index → README.md in the project root. Written LAST, after
the other documents exist. Fill every {placeholder} from the code and config. Keep it
short: it routes readers to the documents, it doesn't replace them.
All links are relative to the project root, so they start with documentation/.
Leave out links to documents that weren't written.
-->
# RubyPdfPlayer

{One or two sentences: a Windows application for language students. It turns a PDF into a text
split by speaker and reads it aloud sentence by sentence, with time to repeat.}

![{Main window with an open exercise}](documentation/img/main-window.png)

## For users

- [User guide](documentation/user-guide.md): how to use the application

## For developers

- [Architecture](documentation/architecture.md): how the parts fit together and why
- [Reference](documentation/reference/): the types of Core, LLM.Client, Audio and UI
- [How-to guides](documentation/howto/): build, test, extend

## Quick start

Requirements: {Windows version from the UI TargetFramework}, {.NET SDK from the TargetFramework}.

```powershell
dotnet build
dotnet test
dotnet run --project src/RubyPdfPlayer.UI
```

{API keys: which ones are needed for what, and that they are entered in **Settings**.}

## Projects

| Project | Purpose |
|---|---|
| `RubyPdfPlayer.Core` | {one line} |
| `RubyPdfPlayer.LLM.Client` | {one line} |
| `RubyPdfPlayer.Audio` | {one line} |
| `RubyPdfPlayer.UI` | {one line} |

Each project has its unit tests in `tests/<project>.Tests`.

## Status and limitations

{Known limitations, e.g. Windows only, limits of a PDF, supported languages. Omit if none.}
