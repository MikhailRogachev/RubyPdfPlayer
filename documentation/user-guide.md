# User guide

Pdf Files Player helps you practice listening and speaking in German, English or Russian. It turns a PDF into a text split by speaker and reads it aloud, sentence by sentence, with time for you to repeat.

- [Install the application](#install-the-application)
- [The main window](#the-main-window)
- [Settings and API keys](#settings-and-api-keys)
- [Get the text from a PDF](#get-the-text-from-a-pdf)
- [Listen and repeat](#listen-and-repeat)
- [Manage saved exercises](#manage-saved-exercises)
- [Correct a text](#correct-a-text)
- [Save the audio as MP3](#save-the-audio-as-mp3)
- [Messages and what to do](#messages-and-what-to-do)
- [Your files](#your-files)
- [Remove the application](#remove-the-application)

## Install the application

You need **Windows 11** and an internet connection.

1. Open the download link you received, and download `PdfFilesPlayer-1.0.0-Setup.exe`.
2. Start the file. Windows may warn you that it doesn't know the publisher, because the application has no paid signing certificate. Continue only if you got the link from a person you trust: click **More info**, then **Run anyway**.
3. Choose the language of the installer: English, German or Russian.
4. If your PC doesn't have the Microsoft .NET 10 Desktop Runtime, the installer asks to download it from Microsoft. Choose **Yes**. Windows then asks for an administrator. If you choose **No**, the installation stops, because the application can't start without it.
5. Follow the steps. The application is installed only for your Windows user, and you find **Pdf Files Player** in the Start menu.

<!-- TODO: screenshot: installer-dotnet.png: the question of the installer about the .NET 10 Desktop Runtime -->

## The main window

![Main window with the saved exercises and the New from PDF panel on the left, and an empty text area](img/app-window.png)

| Part | What you do there |
|---|---|
| **Saved exercises** (top left) | Open an exercise again. The newest is at the top |
| **New from PDF** (bottom left) | Get the text from a new PDF |
| **Settings** (below) | Enter your API keys and choose the colors |
| Middle | Read the text. The line at the bottom shows progress, success and errors |
| **Audio** (right) | Choose voices and listen. You see it only when an exercise is open |

## Settings and API keys

![Settings window with the sections Appearance, Text from PDF, Claude Opus 5.5, Gemini 4 Hydrogen and Voices. Saved keys are shown as dots](img/settings.png)

The application uses online services, and each service needs its own key. A key is like a password: never share it and never show it in a screenshot.

| Section | What it is for | Do you need it? |
|---|---|---|
| **Claude Opus 5.5** | Reads the text in a PDF | One of these two is enough |
| **Gemini 4 Hydrogen** | Reads the text in a PDF | One of these two is enough |
| **Voices** | Speaks the sentences | Yes, for listening and for MP3 files |

The Gemini key and the key for the voices both come from Google, but they are two different settings.

### Get the keys

- **Claude:** create a key in the [Claude Console](https://platform.claude.com/).
- **Gemini:** create a key in Google AI Studio. See [Using Gemini API keys](https://ai.google.dev/gemini-api/docs/api-key).
- **Voices:** [enable Cloud Text-to-Speech](https://docs.cloud.google.com/text-to-speech/docs/get-started) in a Google Cloud project. Then open **APIs & Services > Credentials** in the Google Cloud console and create an API key.

**These services can cost money.** Look at the prices before you start: [Claude](https://claude.com/pricing), [Gemini](https://ai.google.dev/gemini-api/docs/pricing), [voices](https://cloud.google.com/text-to-speech/pricing).

**Your texts leave your PC.** The PDF is sent to Anthropic (Claude) or Google (Gemini), and the sentences are sent to Google for the voices. Don't use PDFs with private or confidential content. With a free Gemini key, Google may also use your content to improve its products; see the Gemini price page.

### Enter a key

1. Click **Settings**. At the first start, the application offers to open it.
2. Paste the key into the field **API key**. You see only dots.
3. Click **Check**. The application asks the service whether the key works. Nothing is generated.
4. Click **Save**. The key works at once.

To replace a saved key, click **Change**. **Keep old** goes back to the saved key. If you leave the new field empty and save, the key is removed.

### Other settings

- **Colors:** **Follow Windows**, **Light** or **Dark**.
- **Default model:** the model that is already chosen when you start the application.
- **Model ID:** the technical name of the Gemini model. Change it only if you were told to.

## Get the text from a PDF

Your PDF must follow these rules:

| | Limit |
|---|---|
| Pages | At most 3 |
| Characters | At most 10,000 in the whole document |
| Password | Not allowed |
| Form fields to fill in | Not allowed |

A longer text is not shortened: the application tells you and stops.

### 1. Choose the file

![Windows dialog to choose a PDF file, with one file selected](img/choose-pdf-file.png)

Click **Choose file**, select your PDF and click **Open**.

### 2. Choose the language

![The Language list is open and shows German, English and Russian](img/choose-language.png)

Choose the **Language** of the text you want to practice: **German**, **English** or **Russian**. If the PDF has text in other languages too, for example a translation, it is left out. Nothing is translated.

### 3. Choose the model

![The Model list is open and shows Claude Opus 5.5 and Gemini 4 Hydrogen](img/choose-model.png)

Your default **Model** is already chosen. A model that can't be used shows the reason, for example "Gemini 4 Hydrogen (no API key)".

### 4. Get the text

![File, language and model are chosen, and the Get text button is active](img/get-text.png)

Click **Get text**. This can take a few minutes. To stop, click **Cancel**.

The new exercise appears in **Saved exercises**, and its text opens. If you already have the text of this PDF in this language, the application asks whether to replace it. Choose **No** to open the saved text.

## Listen and repeat

![Text of an exercise with two speakers, and next to it the Audio panel with voices, sliders and the buttons Listen, Save audio and Show in folder](img/text-audio-panel.png)

Click **Listen**. At the first time, the application prepares all sentences. Then it plays them one after the other, and after each sentence you have time to repeat it aloud.

- The sentence that is played is highlighted, and the text moves with it.
- **Pause** stops for a moment, and **Continue** goes on. **Stop** ends it, and the next time it starts from the beginning.
- **Click a sentence** in the text to hear only this one. **Listen** then starts from it.

<!-- TODO: screenshot: listening.png: an exercise while it is played, with a highlighted sentence and the buttons Pause and Stop -->

### Choose the voices

Every speaker has an own voice. The application suggests one, and you can choose another in the list. Click ▶ next to the list to hear a sample: the first sentence of this speaker.

If you choose a voice that another speaker already has, the two speakers swap their voices.

If the text has titles or instructions, you see **Include narrator**. It is off at the start. Switch it on to hear these sentences too, with their own voice.

### Speed, time and repeats

| Setting | From | To | At the start |
|---|---|---|---|
| **Audio speed** | 0.5× (slow) | 1.5× (fast) | 1.0× (normal) |
| **Time between sentences** | 0 seconds | 20 seconds | 3 seconds |
| **Repeat each sentence** | 1× | 5× | 1× |

You can change everything while you listen: you hear it from the next sentence. Your choices are saved for each exercise.

**Tip:** start with a slow speed and a long time between the sentences. Later, make it faster.

## Manage saved exercises

![Right-click menu of a saved exercise with Rename, Show in folder and Delete](img/file-manager.png)

Click an exercise to open it. You don't need the PDF any more, and reading the saved text costs nothing.

Click an exercise with the right mouse button for more:

| Menu | Key | What it does |
|---|---|---|
| **Rename** | F2 | Changes the name in the list. The files keep the name of the PDF |
| **Show in folder** | | Opens the folder with the file of the exercise |
| **Delete** | Del | Asks first, then moves the exercise to the Recycle Bin. A saved MP3 file stays in its folder |

## Correct a text

The model can make mistakes, for example give a line to the wrong speaker.

![The Edit button above the text of an exercise](img/file-edit.png)

Open the exercise and click **Edit**.

![The editor with the names and gender of two speakers, and one row with speaker and text for each line](img/file-edit-panel.png)

- **Speakers:** change the name, and choose **Female**, **Male** or **Unknown**. If the voice doesn't fit any more, the application suggests a new one.
- **Text:** choose the speaker of each line, and correct the text. To remove a line, delete its text.

Click **Save changes**. With **Cancel**, the text stays as it was; the application asks before your changes are lost.

## Save the audio as MP3

With an MP3 file, you can practice without the application, for example on your phone.

**1. Open the exercise** in **Saved exercises**, and choose the voices, the speed, the time and the repeats.

![An exercise is selected in the list, and its text and the Audio panel are open](img/exercie-selected.png)

**2. Click Save audio.** The line at the bottom shows when the file is ready, how long it is and where it is. The MP3 file has the same time between the sentences and the same repeats as in the application. It can be at most 2 hours long.

![The Save audio button, and the message with the length and the place of the MP3 file](img/save-audio.png)

**3. Click Show in folder** to find the file. You see this button only when the exercise has an MP3 file.

![Windows Explorer with the MP3 file selected, next to the Show in folder button](img/show-audio.png)

If you change a voice or a setting later, save the audio again. The application asks before it replaces the file.

## Messages and what to do

| Message | What to do |
|---|---|
| "No model can be used yet. Add an API key in the settings." | Enter a key for Claude or Gemini in **Settings** |
| "The voices need a Google Cloud Text-to-Speech key. Add it in the settings." | Enter the key under **Voices** in **Settings** |
| "The saved API keys can't be read: they belong to another PC or another Windows user. …" | Enter your keys again in **Settings** |
| "… doesn't accept this key." | Copy the key again, without spaces. Check that you use it in the right section |
| "This key can't be used for the voices: …" | Read the reason. Often, Text-to-Speech is not enabled in the Google Cloud project |
| "… has 5 pages. The limit is 3 pages." | Use a shorter PDF, or split it |
| "… has 12000 characters. The limit is 10000 for the whole document." | Use a PDF with less text |
| "… is password-protected. Remove the protection and try again." | Save the PDF without a password |
| "… contains form elements, such as fields to fill in. Use a PDF without a form." | Print the PDF to a new PDF file, and use that one |
| "… has no German text." | Choose the language that is in the PDF |
| "Gemini is busy at the moment. Try again in a few minutes or choose another model." | Wait, or choose Claude |
| "The connection to Gemini was closed after … seconds, before the answer was complete. …" | Try again. If you use a VPN, try without it |
| "The audio would be … hours long. The limit is 2 hours. …" | Choose fewer repeats or less time between the sentences |

For other problems, the log files can help the person who supports you. They contain no keys and no text of your PDFs.

## Your files

Everything is in the folder `.rubypdfplayer` in your Windows user folder. To open it, press **Windows**+**R**, enter `%USERPROFILE%\.rubypdfplayer` and press **Enter**.

| Folder or file | Content |
|---|---|
| `exercises` | Your texts, and your choices for the audio |
| `audio` | Your MP3 files |
| `logs` | Log files of the last 14 days on which you used the application |
| `settings.json` | Your settings and your encrypted keys |

Your keys are encrypted: only your Windows user on this PC can use them. If you get a new PC, you need to enter them again. Keep a copy in a password manager.

## Remove the application

Open **Settings > Apps > Installed apps** in Windows, and uninstall **Pdf Files Player**.

You are asked whether to delete your exercises, MP3 files, settings and API keys too. Choose **No** to keep them. **Yes** deletes them at once, and you can't get them back.
