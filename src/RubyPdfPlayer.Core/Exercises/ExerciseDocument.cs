using System.Text.Json.Serialization;

namespace RubyPdfPlayer.Core.Exercises;

/// <summary>
/// The exercise JSON file: written by LLM.Client, read by Audio.
/// One file per PDF and language in <see cref="Settings.AppFolders.ExercisesFolder"/>.
/// </summary>
public sealed class ExerciseDocument
{
    /// <summary>The PDF file name the exercise was made from, e.g. <c>Lektion5.pdf</c>.</summary>
    public string SourcePdf { get; set; } = string.Empty;

    /// <summary>The name the user gave the exercise, or <c>null</c>: then the list shows the name of the PDF. File names never change.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; set; }

    /// <summary>The model id that recognized the text, e.g. <c>claude-opus-5-5</c>.</summary>
    public string Model { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public ExerciseLanguage Language { get; set; }

    public List<Speaker> Speakers { get; set; } = [];

    public List<Segment> Segments { get; set; } = [];

    /// <summary>All segment texts joined, for the character limit check.</summary>
    [JsonIgnore]
    public string FullText => string.Concat(Segments.Select(s => s.Text));

    /// <summary>The number of people in the text; the narrator doesn't count.</summary>
    [JsonIgnore]
    public int PersonCount => Speakers.Count(s => !s.IsNarrator);
}
