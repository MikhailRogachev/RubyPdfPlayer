# RubyPdfPlayer.Audio

Turns an exercise JSON file into audio for listening and repeating. Project-wide rules are in the root `CLAUDE.md`.

## Boundaries
- References only `RubyPdfPlayer.Core`. Reads exercises through `IExerciseStore`; never calls an LLM and never changes the exercise file
- No UI code. Playing audio and encoding MP3 need Windows: they are behind interfaces and implemented in `RubyPdfPlayer.UI`, so this project stays `net10.0`

## Architecture
```mermaid
flowchart TD
    UI["RubyPdfPlayer.UI: Listen, Save audio"] --> Service["AudioService"]
    subgraph Audio["RubyPdfPlayer.Audio"]
        Service --> Sentences["SentenceSplitter: segments to sentences"]
        Service --> Voices["VoiceAssigner: one voice per speaker"]
        Service --> Options["IAudioSettingsStore: saved choices"]
        Service --> Cache["SentenceCache"]
        Cache --> Synthesizer["ISpeechSynthesizer"]
        Service --> Composer["AudioComposer: sentences and silence"]
        Synthesizer --> Google["GoogleSpeechSynthesizer"]
    end
    Google --> Api["Google Cloud Text-to-Speech"]
```

## Sentences
- The unit of the audio is the **sentence**: it is generated, cached and followed by a pause. Use this word in code, UI and documentation, not "phrase"
- A segment (one speaker turn) has one or more sentences. All of them have the voice of the speaker
- When it is not clear whether a period ends a sentence, `SentenceSplitter` doesn't split: a long sentence is better than a pause in the middle of one. Add a test case for every new rule
- Don't split inside abbreviations, ordinal numbers and dates, such as "z. B.", "Dr.", "am 3. Mai" or "т. е."

## Settings of an audio
- **Audio speed**: 0.5 to 1.5, where 1.0 is normal. Sent to the speech service as the speaking rate, never by stretching a finished recording
- **Time between sentences**: 0 to 20 seconds, so the user can repeat the sentence. The application adds the silence itself: never ask the speech service for it
- **Repeats**: every sentence is read 1 to 5 times, with the time between sentences after each. It applies to listening and to the final file
- **Include narrator**: off by default. When off, the sentences of the narrator are left out of the audio, and the narrator needs no voice

## Saved choices
- The voices, audio speed, time between sentences, repeats and "Include narrator" are saved per exercise, next to the exercise file: `<pdf name>.<language>.audio.json`. The exercise file stays unchanged
- When there is no such file, or it can't be read, use the suggested voices and the default values. Log a damaged file; it must not stop the user
- The file refers to speakers by `id`. If the exercise was replaced and the speakers differ, keep the choices that still fit and suggest voices for the others
- Files ending with `.audio.json` are not exercises: never list or load them as one

## Voices
- A speaker has the same voice in the whole exercise, and no two speakers share a voice. The narrator has its own voice too
- Known gender: a voice of this gender. Unknown gender: female and male in turn
- `VoiceAssigner` suggests a voice for every speaker, so the user can listen without choosing anything. The suggestion is always the same for the same exercise
- The user can change the voice of each speaker. If another speaker already has the chosen voice, the two speakers swap voices. This rule is in this project, not in the UI
- The user's choice wins over the gender in the exercise. It never changes the gender there
- When the user corrects the gender in the editor, `ForgetUnfittingVoices` removes the saved voice of this speaker if it doesn't fit, so a new one is suggested. The other voices stay
- Sample of a voice: the first sentence of this speaker, with the chosen voice and speed. It goes through the cache, so it is not generated again for the audio
- More speakers than voices: report it, never use a voice twice

## Speech service
- Google Cloud Text-to-Speech through its official C# client (`Google.Cloud.TextToSpeech.V1`), voices "Chirp 3: HD": the same 30 voices (14 female, 16 male) for German, English and Russian. Voice name: `<locale>-Chirp3-HD-<name>`
- Only `GoogleSpeechSynthesizer` uses the Google client
- The key is `speech.apiKey` in `settings.json`, separate from the Gemini key (`credentials.Google`). Never log or print it. Without it, the result is `NoApiKey`
- The user can change the key while the application runs: `GoogleSpeechSynthesizer` creates a new client when the key is different
- `SpeechKeyChecker` checks a key for the settings window. It asks for the list of voices and speaks nothing, so it costs nothing
- The format inside the application is always 24 kHz, 16 bit, mono (`PcmFormat`)
- At most 4 sentences are requested at the same time, each with a time limit of 60 seconds and at most 3 tries

## Preview and final file
- **Listen** plays the audio in the application, sentence by sentence, without creating a file. **Save audio** writes the final file
- For listening, the UI calls `PrepareAsync` once and then `GenerateSentenceAsync` for each sentence, with the current choices. So a change is heard from the next sentence
- `GenerateAsync` joins everything for the final file. More than 2 hours (`MaxDuration`) is refused: it would need too much memory
- `AudioService.GetSentences` is the only place that gives sentences their number. The UI uses it to show and highlight them
- Both use the same sentences from the cache, so saving after listening costs nothing. The cache is in memory only: it is empty after a restart
- A sentence is generated again only when its text, voice or speed changes. Changing the time between sentences never calls the service
- Final file: `%USERPROFILE%\.rubypdfplayer\audio\<pdf name>.<language>.mp3`. Ask before replacing an existing file

## Failures
- As in `RubyPdfPlayer.LLM.Client`: return a result with a message for the user, log every failure, write no file. A timeout is not a cancel

## Tests
- Never call the real speech service in the tests that `dotnet test` runs: use a fake `ISpeechSynthesizer`
- Use a temporary folder, never the real `%USERPROFILE%\.rubypdfplayer`

## Open questions
- Sign-in to Google: does an API key work, or is a service account file needed?
