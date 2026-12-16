using System.Text.Json.Serialization;

namespace RubyPdfPlayer.Core.Exercises;

/// <summary>A person in the text, or the narrator.</summary>
/// <param name="Id">Referenced by <see cref="Segment.Speaker"/>, e.g. <c>S1</c>, or <c>N</c> for the narrator.</param>
/// <param name="Name">The name from the text, e.g. <c>Anna</c>.</param>
/// <param name="Gender">Used by Audio to choose a voice.</param>
public sealed record Speaker(string Id, string Name, Gender Gender)
{
    /// <summary>The narrator's id. Narration, headings and instructions belong to the narrator, who is not counted as a person.</summary>
    public const string NarratorId = "N";

    [JsonIgnore]
    public bool IsNarrator => Id == NarratorId;
}
