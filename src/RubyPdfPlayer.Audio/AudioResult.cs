using RubyPdfPlayer.Audio.Sound;

namespace RubyPdfPlayer.Audio;

/// <summary>The outcome of generating audio.</summary>
public enum AudioStatus
{
    Success,

    /// <summary>The settings have no API key for the speech service.</summary>
    NoApiKey,

    /// <summary>There is no sentence to read, e.g. only the narrator speaks and it is not included.</summary>
    NothingToRead,

    /// <summary>The text has more speakers than there are voices.</summary>
    TooManySpeakers,

    /// <summary>The audio would be longer than <see cref="AudioService.MaxDuration"/>.</summary>
    TooLong,

    /// <summary>The speech service failed.</summary>
    SpeechError,

    /// <summary>The speech service took too long to answer.</summary>
    TimedOut,

    /// <summary>The user cancelled.</summary>
    Cancelled,
}

/// <summary>
/// What happened, with a message for the user. <see cref="Samples"/> is set only for <see cref="AudioStatus.Success"/>,
/// and not by <see cref="AudioService.PrepareAsync"/>.
/// </summary>
/// <param name="Samples">The sound in the format of <see cref="PcmFormat"/>.</param>
public sealed record AudioResult(AudioStatus Status, string Message, byte[]? Samples = null)
{
    public bool IsSuccess => Status == AudioStatus.Success;

    public TimeSpan Duration => TimeSpan.FromSeconds((Samples?.Length ?? 0) / (double)PcmFormat.BytesPerSecond);
}

/// <summary>How many sentences are ready.</summary>
public sealed record AudioProgress(int Ready, int Total);
