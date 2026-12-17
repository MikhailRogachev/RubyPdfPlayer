<!--
TEMPLATE: reference (Diátaxis: reference) → documentation/reference/{area}.md, one file per area:
core-exercises, core-settings, core-validation, llm-recognition, llm-providers, llm-prompts,
audio-service, audio-voices, audio-speech, ui-view-models, ui-services.
Join small areas; don't write a file for one small type.
Complete, precise, no storytelling. Names, signatures, defaults, ranges and exceptions are
copied from the code; existing /// <summary> comments are a good source, but check them
against the body. Public members only. Examples: from tests (tests/*.Tests) or real call sites,
with made-up text and keys.
-->
# `{Namespace or area}`

`{src/RubyPdfPlayer.Core/Folder/}`: {one sentence: responsibility}.

## `{TypeName}` ({class | record | static class | interface | enum})

{What it is, one or two sentences.} File: `{path/File.cs}`.

### `{Member}({Type param, ...})`

{What it does.}

| Parameter | Type | Unit / range | Description |
|---|---|---|---|
| `{name}` | `{string | int | CancellationToken}` | {seconds, characters, pages; limits} | {meaning} |

**Returns:** `{type}`: {meaning; for a result type, its statuses}
**Throws:** `{ArgumentException}` when {condition}

```csharp
{short example, taken from a test or a real call site}
```

## Constants and limits

| Name | Value | Unit | Meaning |
|---|---|---|---|
| `{InputLimits.MaxPages}` | `{value}` | {pages} | {meaning} |

## Related

- [Architecture](../architecture.md#{anchor})
- Tests: `{tests/RubyPdfPlayer.Core.Tests/Folder/TypeTests.cs}`
