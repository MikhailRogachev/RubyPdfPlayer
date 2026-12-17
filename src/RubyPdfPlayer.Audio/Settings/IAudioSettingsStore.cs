using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Settings;

/// <summary>Remembers the user's audio settings for each exercise.</summary>
public interface IAudioSettingsStore
{
    /// <summary>
    /// Returns the saved settings, or the defaults when there are none or the file is damaged.
    /// Every speaker has a voice: saved ones that still fit are kept, the others are suggested.
    /// </summary>
    /// <exception cref="Voices.TooManySpeakersException">There are more speakers than voices.</exception>
    AudioSettings Load(ExerciseDocument exercise);

    /// <summary>Saves the settings. A failure is logged and returned as <c>false</c>: it must not stop the user.</summary>
    bool Save(ExerciseDocument exercise, AudioSettings settings);
}
