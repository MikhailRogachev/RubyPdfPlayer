# Glossary

One term per concept across all docs. Each entry names where it lives in code;
re-check the source before relying on an entry. New terms go into the project
glossary in `documentation/architecture.md`, not here.

| Term | Meaning | Code |
|---|---|---|
| Exercise | The text of one PDF in one language, split by speaker; one JSON file | `Core/Exercises/ExerciseDocument.cs` |
| Title | The optional name the user gives an exercise; file names keep the PDF name | `ExerciseDocument.Title` |
| Segment | One turn of one speaker; has one or more sentences. In the user guide: "line" | `Core/Exercises/Segment.cs` |
| Sentence | The unit of the audio: highlighted, played, repeated. Never "phrase" | `Audio/Sentences/ExerciseSentence.cs`, `SentenceSplitter.cs` |
| Speaker | A person in the text, or the narrator. In the user guide: "speaker" too, not "actor" | `Core/Exercises/Speaker.cs` |
| Narrator | Reads headings and instructions; not counted as a person, left out by default | `Speaker.NarratorId` |
| Gender | `female`, `male` or `unknown`; used to suggest a voice | `Core/Exercises/Gender.cs` |
| Language | The language the user chose for the exercise: German, English or Russian | `Core/Exercises/ExerciseLanguage.cs` |
| Model | The LLM that reads the PDF, e.g. Claude Opus 5.5 | `Core/Settings/LlmModel.cs` |
| Provider | The company behind a model: Anthropic or Google | `Core/Settings/LlmProvider.cs` |
| Recognition | Sending the PDF to the model and checking its answer | `LLM.Client/Recognition/PdfRecognitionService.cs` |
| Prompt | The instructions for the model, in an editable file | `LLM.Client/Prompts/JsonPromptStore.cs` |
| Input limits | The most pages and characters of a PDF | `Core/Settings/InputLimits.cs` |
| Settings | Default model, models and encrypted API keys | `Core/Settings/AppSettings.cs`, `JsonSettingsStore.cs` |
| Voice | One of Google's "Chirp 3: HD" voices | `Audio/Voices/VoiceCatalog.cs` |
| Suggested voice | The voice a speaker gets before the user chooses one | `Audio/Voices/VoiceAssigner.cs` |
| Sample | The first sentence of a speaker, to hear a voice | `AudioService.GenerateSampleAsync` |
| Audio speed | How fast the voices speak; 1.0 is normal | `AudioSettings.Speed` |
| Time between sentences | The silence after a sentence, to repeat it aloud | `AudioSettings.SecondsBetweenSentences` |
| Repeats | How many times every sentence is read | `AudioSettings.Repeats` |
| Audio choices | Voices, speed, time, repeats and narrator, saved per exercise | `Audio/Settings/JsonAudioSettingsStore.cs` |
| Sentence cache | Spoken sentences kept in memory, so they are not paid for twice | `Audio/Speech/SentenceCache.cs` |

`Core/` = `src/RubyPdfPlayer.Core/`, `LLM.Client/` = `src/RubyPdfPlayer.LLM.Client/`,
`Audio/` = `src/RubyPdfPlayer.Audio/`, `UI/` = `src/RubyPdfPlayer.UI/`.
