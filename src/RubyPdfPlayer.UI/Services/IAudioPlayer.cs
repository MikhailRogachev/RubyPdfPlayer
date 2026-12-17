using System.IO;
using RubyPdfPlayer.Audio.Sound;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Plays sound on the computer.</summary>
public interface IAudioPlayer
{
    /// <summary>Plays the samples to the end. Cancelling stops the sound.</summary>
    /// <param name="samples">The sound in the format of <see cref="PcmFormat"/>.</param>
    /// <exception cref="AudioOutputException">Windows can't play the sound.</exception>
    /// <exception cref="OperationCanceledException">The sound was stopped.</exception>
    Task PlayAsync(byte[] samples, CancellationToken cancellationToken);

    /// <summary>Pauses the sound. A sound that starts later waits too, until <see cref="Resume"/>.</summary>
    void Pause();

    /// <summary>Continues after <see cref="Pause"/>.</summary>
    void Resume();
}

/// <summary>Creates MP3 files.</summary>
public interface IMp3Writer
{
    /// <summary>Writes the samples to an MP3 file and replaces an existing one. On a failure, an existing file stays unchanged.</summary>
    /// <param name="samples">The sound in the format of <see cref="PcmFormat"/>.</param>
    /// <exception cref="AudioOutputException">Windows can't create the MP3 file.</exception>
    /// <exception cref="IOException">The file can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the file or folder.</exception>
    Task WriteAsync(byte[] samples, string path, CancellationToken cancellationToken);
}

/// <summary>Windows can't play a sound or create an MP3 file.</summary>
public sealed class AudioOutputException(string message, Exception? innerException = null)
    : Exception(message, innerException);
