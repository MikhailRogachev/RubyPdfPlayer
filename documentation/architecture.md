# Architecture

This document is for developers. It describes how Pdf Files Player (project name: RubyPdfPlayer) is built and why. For using the application, see the [user guide](user-guide.md).

- [Overview](#overview)
- [Projects](#projects)
- [Components](#components)
- [Exercise data](#exercise-data)
- [From a PDF to an exercise](#from-a-pdf-to-an-exercise)
- [From an exercise to audio](#from-an-exercise-to-audio)
- [Start and settings](#start-and-settings)
- [Files on the user's PC](#files-on-the-users-pc)
- [Errors and logging](#errors-and-logging)
- [Security and privacy](#security-and-privacy)
- [Tests, CI and release](#tests-ci-and-release)
- [Key decisions](#key-decisions)
- [Known limitations](#known-limitations)
- [Glossary](#glossary)

## Overview

Pdf Files Player is a Windows desktop application (WPF, .NET 10) for language students. It has two main flows:

1. **Recognition:** a PDF is sent to a large language model (LLM), which returns the text split by speaker. The result is saved as an **exercise**, a JSON file.
2. **Audio:** an exercise is split into sentences, and every speaker gets a voice. Google Cloud Text-to-Speech speaks the sentences. The user listens to them one by one, or saves everything as one MP3 file.

The exercise file connects the two flows. Once it exists, the PDF and the model are no longer needed.

```mermaid
flowchart LR
    User(["Language student"])
    App["Pdf Files Player<br/>WPF application"]
    Claude["Claude API<br/>Anthropic"]
    Gemini["Gemini API<br/>Google"]
    Speech["Cloud Text-to-Speech<br/>Google"]
    Files[("Files in<br/>.rubypdfplayer")]

    User -->|"PDF, language, model"| App
    App -->|"text and audio"| User
    App -->|"PDF and prompt"| Claude
    App -->|"PDF and prompt"| Gemini
    App -->|"sentences"| Speech
    App <-->|"exercises, MP3,<br/>settings, logs"| Files
```

There is no server of our own. The application calls the providers directly, with the API keys of the user. For one PDF it calls either Claude or Gemini, as the user chose.

## Projects

An arrow means "references".

```mermaid
flowchart TD
    UI["RubyPdfPlayer.UI"]
    LLM["RubyPdfPlayer.LLM.Client"]
    Audio["RubyPdfPlayer.Audio"]
    Core["RubyPdfPlayer.Core"]

    UI --> LLM
    UI --> Audio
    UI --> Core
    LLM --> Core
    Audio --> Core
```

| Project | Target framework | Responsibility | Main packages |
|---|---|---|---|
| `RubyPdfPlayer.Core` | `net10.0` | Exercise model, settings, input limits, file stores, shared interfaces | None |
| `RubyPdfPlayer.LLM.Client` | `net10.0` | Checks a PDF, sends it to the model, checks the answer, saves the exercise | `Anthropic`, `Google.GenAI`, `PdfPig` |
| `RubyPdfPlayer.Audio` | `net10.0` | Sentences, voices, speech service, joining the sound | `Google.Cloud.TextToSpeech.V1` |
| `RubyPdfPlayer.UI` | `net10.0-windows10.0.19041.0` | Windows, view models, playback, MP3, encryption of keys, start of the application | `CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection`, `Serilog.Sinks.File` |

Rules between the projects:

- `LLM.Client` and `Audio` don't know each other. They share only the exercise model in `Core`.
- Only `UI` depends on Windows. What needs Windows is behind an interface, for example `ISecretProtector` (declared in `Core`, implemented in `UI`).
- `LLM.Client` and `Audio` never ask the user anything. They return a result with a message, and `UI` shows it or asks the question.

## Components

An arrow means "uses". Small helper classes are left out.

```mermaid
flowchart TD
    subgraph UI["RubyPdfPlayer.UI"]
        MainWindow["MainWindow"]
        MainVM["MainViewModel"]
        AudioVM["AudioViewModel"]
        SettingsVM["SettingsViewModel"]
        WinAudio["WindowsAudio"]
    end

    subgraph LLM["RubyPdfPlayer.LLM.Client"]
        Recognition["PdfRecognitionService"]
        Inspector["PdfInspector"]
        Prompts["JsonPromptStore"]
        Factory["LlmProviderFactory"]
        Providers["AnthropicLlmProvider<br/>GeminiLlmProvider"]
    end

    subgraph Audio["RubyPdfPlayer.Audio"]
        AudioService["AudioService"]
        Splitter["SentenceSplitter"]
        Voices["VoiceAssigner"]
        Cache["SentenceCache"]
        Synth["GoogleSpeechSynthesizer"]
        Choices["JsonAudioSettingsStore"]
    end

    subgraph Core["RubyPdfPlayer.Core"]
        Exercises["JsonExerciseStore"]
        Settings["JsonSettingsStore"]
        Limits["InputLimitsValidator"]
    end

    MainWindow --> MainVM
    MainVM --> AudioVM
    MainVM --> Recognition
    MainVM --> Exercises
    SettingsVM --> Settings
    AudioVM --> AudioService
    AudioVM --> Choices
    AudioVM --> WinAudio

    Recognition --> Limits
    Recognition --> Inspector
    Recognition --> Prompts
    Recognition --> Factory
    Recognition --> Exercises
    Factory --> Providers

    AudioService --> Splitter
    AudioService --> Voices
    AudioService --> Cache
    AudioService --> Synth
    Choices --> Voices
    Choices --> Exercises
```

### Core (`src/RubyPdfPlayer.Core/`)

| Folder | Content |
|---|---|
| `Exercises` | `ExerciseDocument` and its parts, `JsonExerciseStore` |
| `Settings` | `AppSettings`, `JsonSettingsStore`, `InputLimits`, `AppFolders` |
| `Validation` | `InputLimitsValidator` and its results |
| `Interfaces` | `IExerciseStore`, `ISettingsStore`, `IPdfInspector`, `ISecretProtector` |

### LLM.Client (`src/RubyPdfPlayer.LLM.Client/`)

| Folder | Content |
|---|---|
| `Recognition` | `PdfRecognitionService` (the whole flow), the JSON schema for the model, the parser of its answer |
| `Providers` | `ILlmProvider` with one class per provider, `LlmProviderFactory`, `LlmKeyChecker` |
| `Prompts` | `JsonPromptStore` and the default prompt |
| `Pdf` | `PdfInspector`: pages, characters, password and form elements |

Only the provider classes use the SDKs of the providers. They turn SDK errors into `LlmApiException`, so the rest of the code doesn't depend on a provider.

### Audio (`src/RubyPdfPlayer.Audio/`)

| Folder | Content |
|---|---|
| (root) | `AudioService` (the whole flow) and `AudioResult` |
| `Sentences` | `SentenceSplitter`: a segment becomes sentences |
| `Voices` | `VoiceCatalog` (30 voices) and `VoiceAssigner` |
| `Speech` | `GoogleSpeechSynthesizer`, `SentenceCache`, `SpeechKeyChecker` |
| `Sound` | `PcmFormat`, `WavFile`, `AudioComposer` (joins sentences and silence) |
| `Settings` | `AudioSettings` and `JsonAudioSettingsStore`: the choices of the user for each exercise |

### UI (`src/RubyPdfPlayer.UI/`)

The UI follows MVVM with `CommunityToolkit.Mvvm`. The view models hold the logic and use no window or dialog classes. They reach Windows through small interfaces in `Services`, so they can be tested without opening a window.

| View model | Responsibility |
|---|---|
| `MainViewModel` | List of exercises, getting a text, editing, renaming, deleting |
| `AudioViewModel` | Voices and choices, listening, saving as MP3 |
| `SettingsViewModel` | Keys, default model, Gemini model ID, colors |

| Interface | Implementation | Purpose |
|---|---|---|
| `IDialogService` | `DialogService` | Choose a file, ask a question, enter a name |
| `ISettingsDialog` | `SettingsDialog` | Open the settings window |
| `IAudioPlayer`, `IMp3Writer` | `WindowsAudio` | Play sound, create MP3 files |
| `IThemeService` | `FluentThemeService` | Light and dark colors |
| `IRecycleBin` | `RecycleBin` | Delete files so they can be restored |
| `IFileExplorer` | `FileExplorer` | Show a file in its folder |

## Exercise data

```mermaid
classDiagram
    class ExerciseDocument {
        string SourcePdf
        string Title [optional]
        string Model
        DateTimeOffset CreatedAt
        ExerciseLanguage Language
    }
    class Speaker {
        string Id
        string Name
        Gender Gender
    }
    class Segment {
        string Speaker
        string Text
    }
    class ExerciseSentence {
        int Index
        int SegmentIndex
        string SpeakerId
        string Text
    }
    class AudioSettings {
        double Speed
        int SecondsBetweenSentences
        int Repeats
        bool IncludeNarrator
        Dictionary Voices
    }

    ExerciseDocument "1" *-- "many" Speaker
    ExerciseDocument "1" *-- "many" Segment
    Segment ..> Speaker : speaker id
    Segment "1" ..> "many" ExerciseSentence : split when needed
    AudioSettings ..> Speaker : voice per speaker id
```

- `ExerciseDocument` is saved as `<pdf name>.<language>.json`.
- `AudioSettings` is saved next to it, as `<pdf name>.<language>.audio.json`. A change of a voice never changes the exercise file.
- `ExerciseSentence` is never saved. `AudioService.GetSentences` creates the sentences from the segments. It is the only place that numbers them, so the text in the window and the audio always fit together.
- The narrator has the fixed id `N` (`Speaker.NarratorId`). Headings and instructions belong to the narrator.

## From a PDF to an exercise

`PdfRecognitionService.ProcessAsync` runs the whole flow. It stops at the first problem.

```mermaid
sequenceDiagram
    actor User
    participant VM as MainViewModel
    participant Service as PdfRecognitionService
    participant Pdf as PdfInspector
    participant Store as JsonExerciseStore
    participant LLM as ILlmProvider

    User->>VM: Get text
    VM->>Service: ProcessAsync(pdf, language, model)
    Service->>Pdf: pages, characters, password, form
    Pdf-->>Service: accepted
    Service->>Store: Exists?
    opt The exercise exists
        Service-->>VM: AlreadyExists
        VM->>User: Replace the text?
        User-->>VM: Yes
        VM->>Service: ProcessAsync with overwrite
        Note over Service,Pdf: The checks run again
    end
    Service->>LLM: RecognizeAsync(PDF, prompt, JSON schema)
    LLM-->>Service: JSON answer
    Service->>Service: Check format, language, characters
    Service->>Store: Save
    Service-->>VM: Success and path
    VM->>User: Text by speaker
```

If the user answers **No**, the saved exercise is opened and the model is not called.

The steps in order, with the `RecognitionStatus` when one fails. Steps 1 to 4 cost nothing:

| Step | Status when it fails |
|---|---|
| 1. The model has an ID and an API key | `ModelUnavailable` |
| 2. The PDF is readable, has no password and no form elements, and is within the limits | `InvalidPdf`, `PasswordProtected`, `HasFormElements`, `TooManyPages`, `TooManyCharacters` |
| 3. There is no exercise for this PDF and language yet, or the user agreed to replace it | `AlreadyExists` |
| 4. The prompt file is valid | `PromptError` |
| 5. The model answers | `ApiError`, `TimedOut`, `Refused`, `Cancelled` |
| 6. The answer has the right format and language, and is within the character limit | `InvalidResponse`, `LanguageNotFound`, `TooManyCharacters` |
| 7. The exercise file can be written | `SaveFailed` |

- **Limits:** at most 3 pages and 10,000 characters (`InputLimits`). A longer text is rejected, never cut. The characters are counted again in the answer, because the text of a scanned PDF can't be counted before.
- **Language:** the prompt asks only for the text in the chosen language. Other languages are left out, not translated.
- **Format of the answer:** both providers get the same JSON schema (`ExerciseResponseSchema`). The application itself adds the PDF name, the model and the date.
- **Time limit:** 5 minutes for the model call, including all retries (`PdfRecognitionService.ModelTimeout`).
- **Retries:** `GeminiLlmProvider` tries again at most 2 times when Gemini has a server error or the connection is closed. For Claude, the retries of the Anthropic SDK are used.

## From an exercise to audio

`AudioService` generates the sound. Playing it and writing the MP3 file are done in `UI`, because they need Windows.

```mermaid
flowchart TD
    Segments["Segments of<br/>the exercise"] --> Split["SentenceSplitter"]
    Split --> Assign["VoiceAssigner"]
    Assign --> Cached{"In the<br/>SentenceCache?"}
    Cached -->|yes| Sound["Sound of<br/>each sentence"]
    Cached -->|no| Google["GoogleSpeechSynthesizer<br/>at most 4 at a time"]
    Google --> Sound
    Sound -->|"Listen"| Play["WindowsAudio<br/>plays one by one"]
    Sound -->|"Save audio"| Compose["AudioComposer<br/>adds repeats and silence"]
    Compose --> Mp3["WindowsAudio<br/>writes the MP3 file"]
```

- The key of the cache is text, language, voice and speed (`SpeechRequest`). Changing the time between sentences or the repeats never calls the speech service.
- The cache is only in memory and holds up to 200,000,000 bytes, about an hour of audio. Then the oldest sentences are removed.
- Inside the application, sound is always 24 kHz, 16 bit, mono (`PcmFormat`).
- Each sentence has a time limit of 60 seconds, with at most 3 tries.
- An MP3 file of more than 2 hours is refused (`AudioService.MaxDuration`).

### Listening

```mermaid
sequenceDiagram
    actor User
    participant VM as AudioViewModel
    participant Service as AudioService
    participant Player as WindowsAudio

    User->>VM: Listen
    VM->>Service: PrepareAsync(exercise, choices)
    Service-->>VM: all sentences are in the cache
    loop Every sentence, as often as Repeats
        VM->>Service: GenerateSentenceAsync(sentence, current choices)
        Service-->>VM: sound
        VM->>User: Highlight the sentence
        VM->>Player: PlayAsync(sound)
        VM->>Player: PlayAsync(silence)
    end
```

- All sentences are prepared first, so there is no waiting between them.
- The choices are read again for every sentence. A new speed or voice is heard from the next sentence. That sentence is generated during the silence, while the user repeats the current one.
- Only one thing runs at a time. `AudioViewModel.RunAsync` cancels what is running, waits until it has ended, and then starts the next.

### Voices

- Every speaker gets an own voice, of the matching gender if one is free. If the gender is unknown, female and male voices are suggested in turn.
- The suggestion is always the same for the same speakers.
- If the user chooses a voice that another speaker has, the two speakers swap (`VoiceAssigner.Change`).

## Start and settings

`App.xaml.cs` is the only place where the application is put together:

```mermaid
flowchart TD
    Start(["Start"]) --> Load["JsonSettingsStore.Load"]
    Load --> Valid{"File valid?"}
    Valid -->|no| Message["Show the error and the path,<br/>then close. The file stays unchanged"]
    Valid -->|"yes, or created<br/>with defaults"| Container["CreateServices<br/>logging, AddLlmClient, AddAudio, UI"]
    Container --> Theme["Apply the colors"]
    Theme --> Window["Show MainWindow"]
    Window --> Key{"Keys readable, and<br/>a model usable?"}
    Key -->|yes| Ready(["Ready"])
    Key -->|no| Offer["Offer the settings window"]
    Offer --> Ready
```

All services share one `AppSettings` object and read it when they need it. When the user saves the settings, `SettingsViewModel` does this in order:

1. Write the file. If it fails, the window stays open and nothing changes.
2. Copy the new values into the shared object (`AppSettings.CopyFrom`).
3. Apply the colors.

So new keys and models work without a restart.

## Files on the user's PC

Everything is in `%USERPROFILE%\.rubypdfplayer`. The paths are in `AppFolders`.

| File or folder | Content | Written by |
|---|---|---|
| `settings.json` | Models, default model, colors, encrypted API keys | `JsonSettingsStore` |
| `prompt.json` | The instructions for the model. Can be edited without a new build | `JsonPromptStore`, only if it doesn't exist |
| `exercises\<pdf name>.<language>.json` | An exercise | `JsonExerciseStore` |
| `exercises\<pdf name>.<language>.audio.json` | Voices and choices for the audio | `JsonAudioSettingsStore` |
| `audio\<pdf name>.<language>.mp3` | The final audio | `WindowsAudio` |
| `logs\log-<date>.txt` | One log file per day, the last 14 are kept | Serilog |

- The file names come from the PDF. A new name from the user is saved only as `title` in the exercise, so the application still recognizes the PDF.
- Exercises, audio choices, settings and MP3 files are first written to a `.tmp` file and then moved. A failure never leaves half a file.

## Errors and logging

- Expected problems are not exceptions for the UI. `PdfRecognitionService` returns a `RecognitionResult` and `AudioService` an `AudioResult`. Both have a status and a message for the user.
- The view model shows the message in the line at the bottom of the window.
- If getting a text fails, no exercise file is written and an existing one stays unchanged.
- Failures of the two services are logged in one place each, their `Fail` method.
- A time limit and a cancel by the user are different: `TimedOut` is an error, `Cancelled` is not.
- The projects log through `ILogger`. Only `App.xaml.cs` knows Serilog.

## Security and privacy

- **API keys** are encrypted in `settings.json` with the data protection of Windows (`WindowsSecretProtector`). Only the same Windows user on the same PC can read them. A plain key typed into the file is encrypted when the file is loaded.
- **Keys are never shown.** The settings window shows only dots.
- **Logs** must not contain API keys or the text of a PDF.
- **Data that leaves the PC:** the PDF goes to the provider of the chosen model, and the sentences go to Google for the voices.

## Tests, CI and release

```mermaid
flowchart LR
    subgraph Change["Every change"]
        direction TB
        Branch["Task branch"] --> PR["Pull request"]
        PR --> CI["GitHub Actions<br/>build and test on Windows"]
        CI --> Master["master"]
    end
    subgraph Release["A release: installer/build.ps1"]
        direction TB
        Tests["dotnet test"] --> Publish["dotnet publish<br/>win-x64, without .NET"]
        Publish --> Inno["Inno Setup"]
        Inno --> Setup["Setup file in<br/>installer/output"]
    end
    Change --> Release
```

- Each project has a test project in `tests/`. The tests use fakes for the providers, the speech service and the player, and a temporary folder for files. Tests with the real services are marked `[Explicit]` and don't run with `dotnet test`.
- The version is only in `Directory.Build.props`. The window title and the installer take it from there.
- The installer doesn't contain .NET. If the .NET 10 Desktop Runtime is missing, it offers to download it from Microsoft.

## Key decisions

| Decision | Why | Source |
|---|---|---|
| The exercise file connects recognition and audio | A saved exercise opens without the PDF, a model or an API key | `src/RubyPdfPlayer.UI/CLAUDE.md` |
| The user must choose the language | A PDF can have text in several languages, for example a German text with a Russian translation | `CLAUDE.md` |
| All free checks run before the model call | A PDF that can't be used costs nothing | `src/RubyPdfPlayer.LLM.Client/CLAUDE.md` |
| A refusal of a model is never sent to another model | The user decides which model is used | `AnthropicLlmProvider`, `src/RubyPdfPlayer.LLM.Client/CLAUDE.md` |
| The answer of Gemini is streamed | VPNs and proxies often close a connection that is silent for a long time | `GeminiLlmProvider` |
| The prompt is a file, not code | It can be changed without a new build | `src/RubyPdfPlayer.LLM.Client/CLAUDE.md` |
| The speech service is called with plain HTTPS, not gRPC | It also works behind proxies that block gRPC | `GoogleSpeechSynthesizer` |
| The application adds the silence itself | Changing the time between sentences needs no new audio from the service | `src/RubyPdfPlayer.Audio/CLAUDE.md` |
| Spoken sentences are kept in memory | Listening again, or saving after listening, costs nothing | `SentenceCache` |
| If it isn't clear where a sentence ends, it isn't split | A long sentence is better than a pause in the middle of one | `src/RubyPdfPlayer.Audio/CLAUDE.md` |
| Playback and MP3 are in `UI`, behind interfaces | They need Windows, and `Audio` stays `net10.0` | `src/RubyPdfPlayer.Audio/CLAUDE.md` |
| Playback and MP3 use the media functions of Windows | No extra package is needed | `src/RubyPdfPlayer.UI/CLAUDE.md` |
| The installer is shared with a link, not as a GitHub release | The project is public, and the installer is only for people with the link | `CLAUDE.md` |

## Known limitations

- Exercises are identified by the name of the PDF, without its folder. Two different PDFs with the same name and language use the same exercise file. The application asks before it replaces one.
- `prompt.json` is never overwritten. An improved default prompt in a new version doesn't reach users who already have the file.
- The sentence cache is empty after a restart. Listening then calls the speech service again, which can cost money.
- The Windows 11 style uses `ThemeMode`, which is still experimental in .NET 10 (`WPF0001`). Only `FluentThemeService` uses it. Check all windows before moving to a newer .NET version.

## Glossary

| Term | Meaning in this project | Code |
|---|---|---|
| Exercise | The text of one PDF in one language, split by speaker | `ExerciseDocument` |
| Segment | One turn of one speaker, with one or more sentences. In the user guide: "line" | `Segment` |
| Sentence | The unit of the audio: highlighted, played and repeated | `ExerciseSentence` |
| Speaker | A person in the text, or the narrator | `Speaker` |
| Narrator | Reads headings and instructions. Left out of the audio by default | `Speaker.NarratorId` |
| Model | The LLM that reads the PDF, for example Claude Opus 5.5 | `LlmModel` |
| Provider | The company behind a model: Anthropic or Google | `LlmProvider` |
| Recognition | Sending the PDF to the model and checking its answer | `PdfRecognitionService` |
| Audio choices | Voices, speed, time between sentences, repeats and narrator, saved for each exercise | `AudioSettings` |
| Sample | The first sentence of a speaker, to hear a voice | `AudioService.GenerateSampleAsync` |
| Sentence cache | Spoken sentences kept in memory | `SentenceCache` |
