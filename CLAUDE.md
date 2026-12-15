# Project: PDF-files player
## Project Description
This project is designed to assist language school students with listening comprehension exercises.

## Input limits
- A PDF file has at most 3 pages. Check the page count before uploading it to the LLM, and reject a longer file without calling the LLM
- The recognized text has at most 10,000 characters. Check it on the LLM result, and reject a longer text with an error: never truncate it silently
- Keep both values in one place in `RubyPdfPlayer.Core` and use them from there; never hard-code them elsewhere
- The LLM prompt states both limits too

## Settings
- All settings are in one file: `%USERPROFILE%\.rubypdfplayer\settings.json`, loaded when the application starts
- It holds the default model, the list of models the user can choose, and one API key per provider
- Models for now: Claude Opus 5.5 (`claude-opus-5-5`, Anthropic) and Gemini 4 Hydrogen (Google). The user fills in the Gemini model ID; never guess it
- API keys are stored as plain text for now (no encryption). Never log or print them
- On first run the file is created with defaults. An existing file is never overwritten when it can't be parsed: report the error instead
- Tests never touch the real settings file: they use a temporary folder

## Project structure
- `RubyPdfPlayer.Core`: contains base classes, common interfaces, constants, enumerators
- `RubyPdfPlayer.UI`: contains user interface
- `RubyPdfPlayer.LLM.Client`: contains services to connect to AI LLM models, send request and receive responses
- `RubyPdfPlayer.Audio`: contains services to transform `RubyPdfPlayer.LLM.Client` responses to audio
- `RubyPdfPlayer.Core.Tests`: contains unit tests for `RubyPdfPlayer.Core`
- `RubyPdfPlayer.UI.Tests`: contains unit tests for `RubyPdfPlayer.UI`
- `RubyPdfPlayer.Audio.Tests`: contains unit tests for `RubyPdfPlayer.Audio`
- `RubyPdfPlayer.LLM.Client.Tests`: contains unit tests for `RubyPdfPlayer.LLM.Client`

## Technologies
- WPF
- MVVM
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.Core` and `RubyPdfPlayer.Core.Tests` (Core has no WPF dependency)
- `TargetFramework`: `net10.0-windows10.0.19041.0` for `RubyPdfPlayer.UI` and `RubyPdfPlayer.UI.Tests`
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.Audio` and `RubyPdfPlayer.Audio.Tests`
- `TargetFramework`: `net10.0` for `RubyPdfPlayer.LLM.Client` and `RubyPdfPlayer.LLM.Client.Tests`
- `Python` scripts to send request and receive responses to the AI LLM
- AI LLM to use `Hydrogen`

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

## Rules
- Do not modify or delete existing tests just to make them pass. If a test fails, fix the implementation code. If you believe the bug is in the test itself, ask first
- Never commit or push directly to `master`. Create a separate branch for each task
- Run `dotnet test` before committing: all tests must pass
- Ask before creating any commit. Ask again before any push: approval to commit is not approval to push
- Do not install the GitHub CLI (`gh`)
- Merge changes into `master` only via pull request. The user opens the PR on GitHub: provide the compare link and a ready-to-paste PR description
- Commit messages and PR descriptions list every part of the change
  (code, tests, CLAUDE.md, CI), not only the main feature
- Do not change `global.json` without an explicit request
- Do not change the version in `Directory.Build.props` without an explicit request
- Do not modify `.github/workflows/` without an explicit request