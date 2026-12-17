<!--
TEMPLATE: end-user guide (Diátaxis: tutorial + how-to) → documentation/user-guide.md.
If the file exists, extend it: keep every image link and its order.
Reader: a language student, not a programmer: no class names, no JSON.
Every label in **bold** is copied from the .xaml (Content, Header, Text, Title), without the "_".
Every range, default and message is copied from the code (InputLimits, AudioSettings, view models).
The file names below are suggestions. An image that doesn't exist yet → instead of the link, an
HTML comment "TODO: screenshot: <file name>: what to capture" at that place.
Screenshots: use a made-up text, never a page of a textbook, and no readable API key.
-->
# User guide

{One or two sentences: turn a PDF into a text split by speaker, listen to it sentence by
sentence and repeat.}

## Before you start

![{alt}](img/settings.png)

1. {Which keys are needed for what: a model for the text, the voices for the audio. Where to get
   them: link to the provider's page.}
2. {Open **Settings**, enter the key, **Check**, **Save**.}

{Sending a PDF and generating voices can cost money: link to the price pages, no prices here.
The PDF goes to the provider of the chosen model, the sentences to Google.}

## The main window

![{alt: what main-window.png shows}](img/main-window.png)

{Left: saved exercises and new text. Middle: the text. Right: audio. Bottom: messages. One line each.}

## Get the text from a PDF

![{alt}](img/new-from-pdf.png)

1. Click **{Choose file}**.
2. Choose the **{Language}** and the **{Model}**.
3. Click **{Get text}**. {How long it can take; Cancel.}

| A PDF can have | Limit |
|---|---|
| Pages | {MaxPages} |
| Characters | {MaxCharacters} |

{Password, forms, several languages in one PDF.}

## Listen and repeat

![{alt}](img/listening.png)

{**Listen**, **Pause**, **Continue**, **Stop**; the highlighted sentence; click one sentence.}

### Choose the voices

{One voice per speaker, the sample button, what happens when a voice is taken, the narrator.}

### Speed, time to repeat and repeats

| Setting | Range | Default |
|---|---|---|
| **{Audio speed}** | {min}–{max} | {default} |
| **{Time between sentences}** | {min}–{max} seconds | {default} |
| **{Repeat each sentence}** | {min}–{max} | {default} |

## Save the audio as MP3

{**Save audio**, where the file is, **Show in folder**.}

## Manage saved exercises

![{alt}](img/exercise-menu.png)

{Open, rename, show in folder, delete (Recycle Bin, the MP3 file stays).}

## Correct a text

![{alt}](img/editing.png)

{**Edit**: names, gender, speaker of a line, text. What happens to an empty line. Save or cancel.}

## Messages and what to do

| Message | Meaning | What to do |
|---|---|---|
| {exact text from the code} | {meaning} | {fix} |

## Your files and keys

{Where the files are. Keys are encrypted for this Windows user on this PC: keep a copy in a
password manager, and enter them again on a new PC.}
