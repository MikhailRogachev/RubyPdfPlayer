# RubyPdfPlayer.LLM.Client

Turns a PDF into an exercise JSON file for `RubyPdfPlayer.Audio`. Project-wide rules (input limits, settings, exercise file format, Git) are in the root `CLAUDE.md`.

## Boundaries
- References only `RubyPdfPlayer.Core`. No UI code (no message boxes, no WPF types) and no audio code
- The UI calls only `PdfRecognitionService`, and `ILlmKeyChecker` for the settings window
- It reports problems and never asks the user anything: the UI shows the message and asks the questions

## Architecture
```mermaid
flowchart TD
    UI["RubyPdfPlayer.UI: MainViewModel"] -->|"PDF path, language, model"| Service
    subgraph Client["RubyPdfPlayer.LLM.Client"]
        Service["PdfRecognitionService"]
        Inspector["PdfInspector"]
        Prompts["JsonPromptStore"]
        Factory["LlmProviderFactory"]
        Parser["LlmExerciseResponse"]
        Claude["AnthropicLlmProvider"]
        Gemini["GeminiLlmProvider"]
        Service --> Inspector
        Service --> Prompts
        Service --> Factory
        Service --> Parser
        Factory --> Claude
        Factory --> Gemini
    end
    Service --> Core["RubyPdfPlayer.Core: settings, limits, JsonExerciseStore"]
    Prompts --> PromptFile[("prompt.json")]
    Claude --> ClaudeApi["Claude API"]
    Gemini --> GeminiApi["Gemini API"]
```

| Folder | Contains |
|---|---|
| `Recognition` | `PdfRecognitionService` (the flow), `RecognitionResult`, the JSON schema sent to the model, and the parser for its answer |
| `Providers` | `ILlmProvider`, one class per provider, and the factory that picks one |
| `Prompts` | Loading `prompt.json` and the default prompt |
| `Pdf` | `PdfInspector`: page and character count, password and form check, with PdfPig |

## Dependency injection
- `AddLlmClient()` in `LlmClientServiceCollectionExtensions` registers this project's services as singletons. Register a new service there, and keep the classes stateless
- The application registers the shared services: `AppSettings` (loaded before the container is built) and `IExerciseStore`, and logging
- The container is built only in `App.xaml.cs` of `RubyPdfPlayer.UI`. Classes get their dependencies through the constructor and never take `IServiceProvider`
- This project references only `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Logging.Abstractions`, not the container or Serilog

## Processing steps
`ProcessAsync` runs these in order and stops at the first problem. Steps 1 to 4 cost nothing: keep every check that doesn't need the model before step 5.

| Step | Status when it fails |
|---|---|
| 1. Take the chosen model, or the default one; check its ID and API key | `ModelUnavailable` |
| 2. Inspect the PDF: readable, no password, no form elements, page limit, character limit of the whole document | `InvalidPdf`, `PasswordProtected`, `HasFormElements`, `TooManyPages`, `TooManyCharacters` |
| 3. Check whether the exercise file for this PDF and language exists | `AlreadyExists` (the UI asks, then calls again with `overwrite: true`) |
| 4. Load the prompt and fill in the limits and the language | `PromptError` |
| 5. Send the PDF and the prompt to the model | `ApiError`, `TimedOut`, `Refused`, `Cancelled` |
| 6. Check the answer: format, chosen language, character limit (for scanned PDFs) | `InvalidResponse`, `LanguageNotFound`, `TooManyCharacters` |
| 7. Save the exercise file | `SaveFailed` |

## Rules
- Expected problems come back as a `RecognitionResult` with a message for the user, not as an exception. Only `Success` writes a file
- Every failure is logged through `Fail` in `PdfRecognitionService`, with the exception if there is one. Return failures only through `Fail`
- File errors (locked, no access, can't be created) stop the process like any other failure
- Every provider sends `LlmRequest.MaxOutputTokens` to its API, and throws `LlmApiException.AnswerCutOff` when the model reaches it. Never save a cut-off answer
- `GeminiLlmProvider` streams the answer and asks for medium thinking (`ThinkingLevel`, Gemini 3 or newer), so the connection is silent for less time: VPNs and proxies often close a silent connection
- `GeminiLlmProvider` tries again at most 2 times when Gemini is busy (503), has another server error (5xx) or the connection is closed. Other errors, such as a wrong key or a reached quota, are reported at once. Only this class retries: the retries of Google's SDK are off. Every retry is logged
- An answer without a finish reason is incomplete: never save it
- `ModelTimeout` (5 minutes) limits the whole model call, including all retries. `Cancelled` is only for the user's own cancel; any other cancellation is `TimedOut`
- The user chooses the model in the UI, which passes it to `ProcessAsync`. Without one, the default model from the settings is used. Choosing a model never changes the default, and an unavailable model is never replaced by another one
- If the model declines a PDF, the result is `Refused`. Never retry with another model, and keep the providers' own fallback features off (such as Claude's server-side fallback): the user can choose another model in the UI
- Only the provider classes use the provider SDKs, and they turn SDK exceptions into `LlmApiException`. Only `PdfInspector` uses PdfPig
- Call the providers through their official C# SDKs
- The model returns only language, speakers and segments, following `ExerciseResponseSchema`. The application adds `sourcePdf`, `model` and `createdAt`
- The prompt is kept in `%USERPROFILE%\.rubypdfplayer\prompt.json`, so it can be edited without rebuilding. On first run it is created from `Prompts/DefaultPrompt.json`; an existing file is never overwritten, so a changed default prompt doesn't reach existing users
- The caller passes the language the user chose. The prompt gets it through `{Language}` and `{LanguageCode}`; if an edited prompt has no `{Language}`, `PromptTemplate.Render` adds the rule. The model returns `other` when the PDF has no text in that language: the result is `LanguageNotFound`
- `ILlmKeyChecker` checks a key and a model ID through `ILlmProvider.CheckAsync`. It asks for the details of the model and generates nothing, so it costs nothing
- Never log or print API keys or PDF contents

## Adding a provider
1. Add a value to `LlmProvider` in Core, and its model and empty credentials to `AppSettings.CreateDefault`
2. Implement `ILlmProvider` in `Providers`, using `ExerciseResponseSchema`
3. Register it in the constructor of `LlmProviderFactory` that takes the `ILoggerFactory`
4. Add an `[Explicit]` test to `LiveProviderTests`

## Tests
- Never call a real LLM API in the tests that `dotnet test` runs: use a fake provider. Real calls are only in `LiveProviderTests`, which are `[Explicit]`
- `GeminiLlmProviderTests` use the real SDK with a fake server on this PC (`FakeGeminiServer`)
- Use a temporary folder, never the real `%USERPROFILE%\.rubypdfplayer`
