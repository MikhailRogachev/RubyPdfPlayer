namespace RubyPdfPlayer.Audio.Settings;

/// <summary>The user's choices for the audio of one exercise.</summary>
public sealed class AudioSettings
{
    public const double MinSpeed = 0.5;
    public const double MaxSpeed = 1.5;
    public const int MaxSecondsBetweenSentences = 20;
    public const int MaxRepeats = 5;

    /// <summary>1.0 is the normal speed, 0.5 is half as fast.</summary>
    public double Speed { get; set; } = 1.0;

    /// <summary>The silence after every sentence, so the user can repeat it.</summary>
    public int SecondsBetweenSentences { get; set; } = 3;

    /// <summary>How many times every sentence is read. 1 is without a repeat.</summary>
    public int Repeats { get; set; } = 1;

    /// <summary>Whether titles, instructions and other text of the narrator are read too.</summary>
    public bool IncludeNarrator { get; set; }

    /// <summary>The voice name for each speaker id. See <see cref="Voices.VoiceAssigner"/>.</summary>
    public Dictionary<string, string> Voices { get; set; } = [];

    /// <summary>Brings values from a hand-edited file into the allowed range.</summary>
    internal void Normalize()
    {
        Speed = Math.Round(Math.Clamp(Speed, MinSpeed, MaxSpeed), 2);
        SecondsBetweenSentences = Math.Clamp(SecondsBetweenSentences, 0, MaxSecondsBetweenSentences);
        Repeats = Math.Clamp(Repeats, 1, MaxRepeats);
        Voices ??= [];
    }
}
