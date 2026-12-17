<!--
TEMPLATE: developer how-to (Diátaxis: how-to) → documentation/howto/{task}.md, one task per file.
Examples: build and run, run the tests (also the [Explicit] live tests), add a model provider,
add a language, change the prompt, add a setting to the settings window.
Commands must exist (root CLAUDE.md "Commands", .csproj).
Project rules from the root CLAUDE.md apply: a branch per task, never master; `dotnet test` before
a commit; the PR is opened on the GitHub website, not with `gh`.
Never show a real API key. No theory here: link to the architecture instead.
-->
# How to {do the task}

**Goal:** {what the reader will have at the end}
**Prerequisites:** {.NET SDK version from the TargetFramework, Windows version from the UI
TargetFramework, API keys if needed, ...}

## Steps

1. {Action}

   ```powershell
   {real command, e.g. dotnet test}
   ```

2. {Action}

## Check the result

{Expected output, window that opens. Don't write the number of tests: it changes often.}

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| {exact message from the code} | {cause} | {fix} |
