namespace RubyPdfPlayer.Audio.Sound;

/// <summary>The one sound format used inside the application: 16-bit mono samples, little-endian, without a header.</summary>
public static class PcmFormat
{
    public const int SampleRate = 24_000;
    public const int BytesPerSample = 2;
    public const int BytesPerSecond = SampleRate * BytesPerSample;
}
