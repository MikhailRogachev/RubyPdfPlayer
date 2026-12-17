---
name: doc-generator
description: Writes and updates the RubyPdfPlayer documentation (C#, WPF, MVVM) in documentation/ plus the index in the root README.md, verified against the code and without changing it - user guide with screenshots, architecture, reference for Core, LLM.Client, Audio and UI, how-to guides, index. Use when asked to document the project, write or update the user guide or the README, describe screenshots, describe the architecture, document PDF recognition, sentences and voices, settings or the view models, or sync docs with the code, e.g. "document the project", "write the user guide", "describe the architecture", "update the docs". Not for explaining code in chat, writing features or tests, editing CLAUDE.md, or Word/PDF output.
---

# doc-generator (RubyPdfPlayer)

Documents the application as it actually is: a student turns a PDF into text
by speaker and listens to it sentence by sentence. The code is the source of
truth; CLAUDE.md files and old docs are hints to verify.

Paths `scripts/`, `assets/`, `references/` are relative to this skill's
folder. Run scripts from the project root, for example
`python .claude/skills/doc-generator/scripts/map_project.py .`
If Python is not installed, say so in the report and do these steps by hand.

## Ground rules
- All documents go into `documentation/`, except the index, which is the
  root `README.md`. Nothing else: not CLAUDE.md, no other docs folder.
  Never change program logic; don't touch `.cs`/`.xaml` files (no XML
  doc comments).
- Every fact (class and member names, parameters, ranges, defaults, units,
  commands, UI labels, messages) must come from a file you opened. UI labels
  come from `.xaml`, not from the sketches in `src/RubyPdfPlayer.UI/CLAUDE.md`.
  Can't confirm it → write `<!-- TODO: verify -->`; a plausible invention is
  worse than a gap.
- Layout:
  - `README.md` (project root): index of all documents (entry point);
    its links start with `documentation/`
  - `documentation/` holds everything else:
    - `user-guide.md`: for students, built around the screenshots in `img/`
    - `architecture.md`: projects, components, data flow, decisions
    - `reference/<area>.md`: public types, one file per area
    - `howto/<task>.md`: developer tasks, one task per file
    - `DOCS-CONFIG.md`: documentation settings
- If a CLAUDE.md file disagrees with the code, document the code and list the
  mismatch in the report: it may be a bug. Don't edit CLAUDE.md.
- Don't document dead or duplicate code as part of the system; list it.
- If `documentation/` or one of these files doesn't exist yet, create it from
  its template after the plan is approved.

## Private data
- Never open anything in the real `%USERPROFILE%\.rubypdfplayer`: the settings
  hold the API keys, and the exercises and logs are the user's own data.
  Take formats and paths from the code and the tests.
- Examples of keys are always placeholders such as `your Gemini key`. Never copy
  a key, not even a part of one, from any source.
- If an image shows a readable key, don't use it and don't repeat what it says.
  Tell the user at once: the key should be replaced.
- Text examples are short and made up. Don't copy text from the user's PDFs:
  it can be from a textbook.

## User guide and its screenshots
Screenshots are in `documentation/img/`, with short lowercase names without
spaces, such as `main-window.png`.
- You can't take screenshots. Describe only images that exist. When a step needs
  a new one, write `<!-- TODO: screenshot: <file name>: what to capture -->` at
  that place, and list all of them in the report so the user can take them in
  one go.
- Keep existing image links, in their order. Don't rename, replace or move
  images; write the text around them.
- Open each image (Read tool) before writing about it: describe what it
  actually shows. Check its labels against the `.xaml` of that window; if they
  differ (old screenshot), follow the `.xaml` and report the image as outdated.
- Give each image a meaningful alt text, and put it under the heading of the
  task it illustrates.
- Images in `img/` not yet linked: use them where they fit, or list them
  in the report.

## Domain facts to check every time
These are project rules (root CLAUDE.md and the CLAUDE.md of each project);
confirm each in code before writing it, and keep the wording consistent:
- Limits of a PDF: pages and characters are in `InputLimits`. No password, no
  form elements. A longer text is rejected, never cut.
- One exercise per PDF and language: German, English or Russian. The user must
  choose the language; other languages in the PDF are left out, not translated.
- The audio is made of **sentences**. Never write "phrase".
- Every speaker has an own voice. The narrator is left out unless the user
  includes it, and is not counted as a person.
- **Listen** creates no file; **Save audio** writes the MP3 file.
- Three API keys: Claude, Gemini and the voices (Google Cloud Text-to-Speech).
  The Gemini key and the key for the voices are different settings. Keys are
  encrypted and work only for the same Windows user on the same PC.
- The text of a PDF is sent to the provider of the chosen model, and the
  sentences to Google. Both can cost money. Say so in the user guide, without
  prices: they change, so link to the price page of the provider.
- Project references: UI → Core, Audio, LLM.Client; Audio → Core;
  LLM.Client → Core. Core references none of them.
Glossary: start from `references/glossary.md`; the project glossary lives
in `documentation/architecture.md`, add new terms there.

## Workflow
1. **Check the working tree.** Run `git status --short` and remember the result.
   If there are changes that aren't documentation, tell the user: the docs
   describe the code as it is now, including these changes. Don't stash or
   revert anything.
2. **Settings.** Read `documentation/DOCS-CONFIG.md`. If missing, read
   `references/config.md` and propose it after step 3.
3. **Explore.** Run `scripts/map_project.py`. Then read: `RubyPdfPlayer.slnx`,
   the `.csproj` files, all CLAUDE.md files, `App.xaml.cs` (all services are
   put together there), the windows (`MainWindow.xaml`, `SettingsWindow.xaml`,
   `TextInputWindow.xaml`), the view models, and the main classes of each
   project: `PdfRecognitionService` and the providers (LLM.Client),
   `AudioService` (Audio), `Exercises`, `Settings` and `Validation` (Core).
   Tests show real usage and edge cases: use them for examples.
4. **Inventory.** For each existing doc and each image in
   `documentation/img/`: keep / update / missing / unused.
5. **Plan, then stop.** Show the files to create or update, one line each,
   plus the settings section if new. Wait for approval.
6. **Write** from `assets/` templates; drop sections that don't apply.
   Order (all under `documentation/`): `architecture.md` →
   `reference/*.md` → `howto/*.md` → `user-guide.md` → the root `README.md`
   last (the index links to the rest; template `assets/README.md`).
   Update the existing root `README.md`; never create `documentation/README.md`.
   Architecture explains *why*: look in CLAUDE.md files, comments and
   `git log`. No reason found → describe *what*, mark *why* as TODO.
7. **Verify.** Run `scripts/check_links.py README.md documentation` and fix broken
   links; review unused images. Re-check every name, range, default, label
   and command against the code. Compared with step 1, `git status` must show
   new changes only in `README.md` and under `documentation/`.
8. **Report.** Files created/updated, TODOs, the list of screenshots to take,
   code/notes mismatches, suspected dead code. Update "Last documented".

## Git
Don't commit, push or open a PR: leave the changes in the working tree
for the user to review. Never work on `master`: if it is the current branch,
ask the user for a task branch first.

## Style
- Reader and language come from the settings. User guide: plain words,
  UI labels in **bold** exactly as on screen (without the `_` of access keys),
  no class names. Developer docs: exact C# names in backticks with the file path.
- Shell examples use `powershell` fences with real commands only
  (`dotnet build`, `dotnet test`, `dotnet format`,
  `dotnet run --project src/RubyPdfPlayer.UI`).
- Relative links. Units always written out (seconds, characters, pages, kHz).

## Example
Bad:  "The audio has a configurable pause between phrases."
Good: "`AudioSettings.SecondsBetweenSentences`
       (`src/RubyPdfPlayer.Audio/Settings/AudioSettings.cs`) is the silence after
       every sentence, from 0 to `MaxSecondsBetweenSentences` (20) seconds. The
       default is 3."
