using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Voices;

/// <summary>
/// Gives every speaker an own voice. The result maps <see cref="Speaker.Id"/> to <see cref="Voice.Name"/>,
/// never has a voice twice, and is always the same for the same speakers.
/// </summary>
public static class VoiceAssigner
{
    /// <summary>
    /// Keeps the voices in <paramref name="chosen"/> that are valid for these speakers, and suggests a voice for the others:
    /// one of their gender, or female and male in turn when the gender is unknown.
    /// </summary>
    /// <exception cref="TooManySpeakersException">There are more speakers than voices.</exception>
    public static Dictionary<string, string> Assign(
        IReadOnlyList<Speaker> speakers, IReadOnlyDictionary<string, string>? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(speakers);

        if (speakers.Count > VoiceCatalog.All.Count)
        {
            throw new TooManySpeakersException(speakers.Count, VoiceCatalog.All.Count);
        }

        var voices = new Dictionary<string, string>();
        foreach (var speaker in speakers)
        {
            if (chosen is not null && chosen.TryGetValue(speaker.Id, out var name)
                && name is not null && VoiceCatalog.Contains(name) && !voices.ContainsValue(name))
            {
                voices[speaker.Id] = name;
            }
        }

        // The narrator comes last, so including it never changes the voices of the people.
        var nextUnknown = Gender.Female;
        foreach (var speaker in speakers.OrderBy(speaker => speaker.IsNarrator))
        {
            var gender = speaker.Gender;
            if (gender == Gender.Unknown)
            {
                gender = nextUnknown;
                nextUnknown = nextUnknown == Gender.Female ? Gender.Male : Gender.Female;
            }

            if (!voices.ContainsKey(speaker.Id))
            {
                var free = VoiceCatalog.All.Where(voice => !voices.ContainsValue(voice.Name)).ToList();
                voices[speaker.Id] = (free.Find(voice => voice.Gender == gender) ?? free[0]).Name;
            }
        }

        return voices;
    }

    /// <summary>Gives a speaker another voice. If another speaker has it, the two swap their voices.</summary>
    public static Dictionary<string, string> Change(
        IReadOnlyDictionary<string, string> voices, string speakerId, string voiceName)
    {
        ArgumentNullException.ThrowIfNull(voices);
        if (!VoiceCatalog.Contains(voiceName))
        {
            throw new ArgumentException($"There is no voice \"{voiceName}\".", nameof(voiceName));
        }

        if (!voices.TryGetValue(speakerId, out var previous))
        {
            throw new ArgumentException($"The speaker \"{speakerId}\" has no voice yet.", nameof(speakerId));
        }

        return voices.ToDictionary(
            pair => pair.Key,
            pair => pair.Key == speakerId ? voiceName : pair.Value == voiceName ? previous : pair.Value);
    }
}

/// <summary>There are more speakers than voices.</summary>
public sealed class TooManySpeakersException(int speakers, int voices)
    : Exception($"The text has {speakers} speakers, but there are only {voices} voices.");
