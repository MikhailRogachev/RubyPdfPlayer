using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Voices;

/// <summary>A voice of the speech service.</summary>
/// <param name="Name">The name shown to the user and stored in the audio settings, e.g. <c>Kore</c>.</param>
/// <param name="Gender"><see cref="Gender.Female"/> or <see cref="Gender.Male"/>.</param>
public sealed record Voice(string Name, Gender Gender);
