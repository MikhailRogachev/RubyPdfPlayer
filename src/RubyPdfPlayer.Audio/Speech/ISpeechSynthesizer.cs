using RubyPdfPlayer.Audio.Sound;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Speech;

/// <summary>One sentence to speak. Two equal requests give the same sound, so it is also the key of the cache.</summary>
public sealed record SpeechRequest(string Text, ExerciseLanguage Language, string Voice, double Speed);

/// <summary>Turns a sentence into sound with a speech service.</summary>
public interface ISpeechSynthesizer
{
    /// <summary>Whether the settings have an API key for the service.</summary>
    bool IsConfigured { get; }

    /// <returns>The samples in the format of <see cref="PcmFormat"/>.</returns>
    /// <exception cref="SpeechException">The service failed.</exception>
    /// <exception cref="OperationCanceledException">The call was cancelled.</exception>
    Task<byte[]> SynthesizeAsync(SpeechRequest request, CancellationToken cancellationToken = default);
}

/// <summary>The speech service failed: network, API key, quota, or an unusable answer.</summary>
public sealed class SpeechException(string message, Exception? innerException = null)
    : Exception(message, innerException);
