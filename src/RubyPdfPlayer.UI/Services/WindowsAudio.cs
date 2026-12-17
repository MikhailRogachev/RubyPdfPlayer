using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using RubyPdfPlayer.Audio.Sound;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Playback;
using Windows.Media.Transcoding;
using Windows.Storage.Streams;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Plays sound and creates MP3 files with the media functions of Windows.</summary>
public sealed class WindowsAudio : IAudioPlayer, IMp3Writer
{
    private MediaPlayer? _player;
    private bool _paused;

    public void Pause()
    {
        _paused = true;
        _player?.Pause();
    }

    public void Resume()
    {
        _paused = false;
        _player?.Play();
    }

    public async Task PlayAsync(byte[] samples, CancellationToken cancellationToken)
    {
        using var wav = await CreateWavStreamAsync(samples);
        using var source = MediaSource.CreateFromStream(wav, "audio/wav");
        using var player = new MediaPlayer();

        // The media keys of the keyboard must not start the sound again.
        player.CommandManager.IsEnabled = false;

        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        player.MediaEnded += (_, _) => ended.TrySetResult();
        player.MediaFailed += (_, e) => ended.TrySetException(
            new AudioOutputException($"Windows can't play the audio: {e.Error}.", e.ExtendedErrorCode));

        player.Source = source;
        _player = player;
        if (!_paused)
        {
            player.Play();
        }

        try
        {
            await ended.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            _player = null;
            player.Pause();
            player.Source = null;
        }
    }

    public async Task WriteAsync(byte[] samples, string path, CancellationToken cancellationToken)
    {
        using var mp3 = new InMemoryRandomAccessStream();
        try
        {
            using var wav = await CreateWavStreamAsync(samples);
            var transcoding = await new MediaTranscoder()
                .PrepareStreamTranscodeAsync(wav, mp3, MediaEncodingProfile.CreateMp3(AudioEncodingQuality.Medium))
                .AsTask(cancellationToken);
            if (!transcoding.CanTranscode)
            {
                throw new AudioOutputException($"Windows can't create MP3 files: {transcoding.FailureReason}.");
            }

            await transcoding.TranscodeAsync().AsTask(cancellationToken);
        }
        catch (COMException ex)
        {
            throw new AudioOutputException($"Windows can't create the MP3 file: {ex.Message}", ex);
        }

        // Write to a temporary file first, so a failure never leaves half a file.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tempPath = path + ".tmp";
        using (var content = mp3.GetInputStreamAt(0).AsStreamForRead())
        using (var file = File.Create(tempPath))
        {
            await content.CopyToAsync(file, cancellationToken);
        }

        File.Move(tempPath, path, overwrite: true);
    }

    private static async Task<InMemoryRandomAccessStream> CreateWavStreamAsync(byte[] samples)
    {
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(WavFile.Write(samples).AsBuffer());
        stream.Seek(0);
        return stream;
    }
}
