using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Audio;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.UI.Services;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI.Tests.ViewModels;

/// <summary>An <see cref="AudioViewModel"/> with a fake speech service, player and MP3 writer.</summary>
internal sealed class AudioFixture
{
    public AudioFixture(string tempDir, JsonExerciseStore exerciseStore, IDialogService dialogs)
    {
        Folder = Path.Combine(tempDir, "audio");
        Store = new JsonAudioSettingsStore(exerciseStore, NullLogger<JsonAudioSettingsStore>.Instance);
        ViewModel = new AudioViewModel(
            new AudioService(Synthesizer, new SentenceCache(), TimeProvider.System, NullLogger<AudioService>.Instance),
            Store, Player, Writer, dialogs, Explorer, new AudioFolder(Folder), NullLogger<AudioViewModel>.Instance);
        ViewModel.MessageChanged += (kind, message) => LastMessage = (kind, message);
    }

    public AudioViewModel ViewModel { get; }

    public string Folder { get; }

    public JsonAudioSettingsStore Store { get; }

    public FakeSynthesizer Synthesizer { get; } = new();

    public FakePlayer Player { get; } = new();

    public FakeWriter Writer { get; } = new();

    public FakeExplorer Explorer { get; } = new();

    public (MessageKind Kind, string Text) LastMessage { get; private set; }

    public sealed class FakeSynthesizer : ISpeechSynthesizer
    {
        public bool IsConfigured { get; set; } = true;

        public SpeechException? Error { get; set; }

        public List<SpeechRequest> Requests { get; } = [];

        /// <summary>The fake speech is the voice and the text, so the test can read what is played.</summary>
        public Task<byte[]> SynthesizeAsync(SpeechRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return Error is null
                ? Task.FromResult(System.Text.Encoding.Unicode.GetBytes($"{request.Voice}: {request.Text}|"))
                : Task.FromException<byte[]>(Error);
        }
    }

    public sealed class FakePlayer : IAudioPlayer
    {
        public List<string> Played { get; } = [];

        public int Stopped { get; private set; }

        public bool PlaysUntilStopped { get; set; }

        public bool IsPaused { get; private set; }

        /// <summary>Called with every sound that isn't silence, before it ends.</summary>
        public Action<string>? Playing { get; set; }

        /// <summary>The seconds of silence that were played.</summary>
        public List<int> Silences { get; } = [];

        public void Pause() => IsPaused = true;

        public void Resume() => IsPaused = false;

        public Exception? Error { get; set; }

        public SemaphoreSlim Started { get; } = new(0);

        public async Task PlayAsync(byte[] samples, CancellationToken cancellationToken)
        {
            if (samples.All(sample => sample == 0))
            {
                Silences.Add(samples.Length / PcmFormat.BytesPerSecond);
                return;
            }

            Played.Add(System.Text.Encoding.Unicode.GetString(samples).Replace("\0", string.Empty));
            Started.Release();
            Playing?.Invoke(Played[^1]);
            if (Error is not null)
            {
                throw Error;
            }

            if (PlaysUntilStopped)
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                finally
                {
                    Stopped++;
                }
            }
        }
    }

    public sealed class FakeExplorer : IFileExplorer
    {
        public List<string> Shown { get; } = [];

        public bool Works { get; set; } = true;

        public bool ShowFile(string path)
        {
            Shown.Add(path);
            return Works;
        }
    }

    public sealed class FakeWriter : IMp3Writer
    {
        public List<string> Written { get; } = [];

        public Exception? Error { get; set; }

        public TaskCompletionSource? Wait { get; set; }

        public async Task WriteAsync(byte[] samples, string path, CancellationToken cancellationToken)
        {
            if (Wait is not null)
            {
                await Wait.Task.WaitAsync(cancellationToken);
            }

            if (Error is not null)
            {
                throw Error;
            }

            Written.Add(path);
        }
    }
}
