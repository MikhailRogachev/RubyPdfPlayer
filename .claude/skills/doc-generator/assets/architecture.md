<!--
TEMPLATE: architecture (Diátaxis: explanation) → documentation/architecture.md. Written FIRST:
it sets the vocabulary (see references/glossary.md) for all other docs.
The value is the WHY. Look for reasons in the CLAUDE.md files (root and per project),
code comments and `git log`. No reason found → describe what, add an HTML comment
"TODO: why?" instead of inventing one.
Take the diagrams from the code; the ones in the CLAUDE.md files can be outdated.
-->
# Architecture

## Overview

{3–5 sentences: what the application does, the four projects in src/, and how a PDF
becomes an exercise and an exercise becomes audio.}

```mermaid
flowchart LR
    UI[RubyPdfPlayer.UI] --> LLM[RubyPdfPlayer.LLM.Client]
    UI --> Audio[RubyPdfPlayer.Audio]
    UI --> Core[RubyPdfPlayer.Core]
    LLM --> Core
    Audio --> Core
    LLM --> Models[(Claude API / Gemini API)]
    Audio --> Speech[(Google Cloud Text-to-Speech)]
```

## Projects

| Project | Target framework | Responsibility | References |
|---|---|---|---|
| `{RubyPdfPlayer.Core}` | `{from .csproj}` | {one line} | {none} |

## Components

### {Component} (`{src/RubyPdfPlayer.X/Folder/}`)

- **Responsibility:** {one sentence}
- **Depends on:** {…}
- **Used by:** {…}
- **Details:** [reference](reference/{component}.md)

## Data flow

### From a PDF to an exercise

{Step by step, with real types and members: choose file, language and model → checks that
cost nothing → call of the model → check of the answer → exercise file. Which checks stop it.}

### From an exercise to audio

{Segments → sentences → one voice per speaker → cache or speech service → listening sentence
by sentence, or one MP3 file.}

## Files on the user's PC

{Everything in `%USERPROFILE%\.rubypdfplayer`, from `AppFolders` and the stores. Never open the
real folder.}

| File or folder | Content | Written by |
|---|---|---|
| `{exercises\\<pdf name>.<language>.json}` | {one line} | `{JsonExerciseStore}` |

## Errors

{How a problem reaches the user: result with a status and a message, log, nothing saved.}

## Key decisions

| Decision | Why | Source |
|---|---|---|
| {e.g. playback and MP3 with the functions of Windows, no package} | {reason} | {CLAUDE.md / commit / comment} |

## Glossary

The project glossary: one term per concept, used by every document. Start from the
skill's references/glossary.md and re-check each entry in code.

| Term | Meaning in this project | Code |
|---|---|---|
| {term} | {definition} | `{Type}` |
