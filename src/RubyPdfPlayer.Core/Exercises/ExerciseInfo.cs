namespace RubyPdfPlayer.Core.Exercises;

/// <summary>A saved exercise in the list of exercises, without its text.</summary>
public sealed record ExerciseInfo(string JsonPath, string SourcePdf, ExerciseLanguage Language, DateTimeOffset CreatedAt);

/// <summary>The content of the exercises folder.</summary>
/// <param name="Exercises">The saved exercises, newest first.</param>
/// <param name="UnreadableFiles">Files that are damaged, not an exercise, or can't be read. The caller logs them.</param>
public sealed record ExerciseList(IReadOnlyList<ExerciseInfo> Exercises, IReadOnlyList<string> UnreadableFiles);
