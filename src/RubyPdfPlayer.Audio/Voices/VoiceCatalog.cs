using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Voices;

/// <summary>Google's "Chirp 3: HD" voices. All of them speak German, English and Russian.</summary>
public static class VoiceCatalog
{
    /// <summary>All voices. The first ones of each gender are suggested first.</summary>
    public static IReadOnlyList<Voice> All { get; } =
    [
        .. Voices(Gender.Female, "Kore", "Leda", "Aoede", "Zephyr", "Achernar", "Autonoe", "Callirrhoe", "Despina",
            "Erinome", "Gacrux", "Laomedeia", "Pulcherrima", "Sulafat", "Vindemiatrix"),
        .. Voices(Gender.Male, "Puck", "Charon", "Orus", "Fenrir", "Achird", "Algenib", "Algieba", "Alnilam",
            "Enceladus", "Iapetus", "Rasalgethi", "Sadachbia", "Sadaltager", "Schedar", "Umbriel", "Zubenelgenubi"),
    ];

    public static bool Contains(string name) => All.Any(voice => voice.Name == name);

    private static IEnumerable<Voice> Voices(Gender gender, params string[] names) =>
        names.Select(name => new Voice(name, gender));
}
