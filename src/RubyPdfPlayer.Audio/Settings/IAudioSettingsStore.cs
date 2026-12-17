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

    /// <summary>The file with the settings. It exists only when the user has changed something.</summary>
    string GetPath(string sourcePdf, ExerciseLanguage language);

    /// <summary>
    /// After the user corrected the gender of speakers: forgets their saved voices that don't fit,
    /// so <see cref="Load"/> suggests new ones. All other voices stay.
    /// </summary>
    /// <returns><c>false</c> when the file can't be saved. The failure is logged.</returns>
    bool ForgetUnfittingVoices(ExerciseDocument exercise, IReadOnlyCollection<string> speakerIds);
}
