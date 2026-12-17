using CommunityToolkit.Mvvm.ComponentModel;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Validation;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>The changes of the user to one exercise: names and gender of the speakers, the text, and who says it.</summary>
public sealed class ExerciseEditor
{
    private readonly ExerciseDocument _exercise;

    public ExerciseEditor(string jsonPath, ExerciseDocument exercise)
    {
        JsonPath = jsonPath;
        _exercise = exercise;

        // Also speakers that only a line mentions, in a hand-edited file. The narrator can always be chosen.
        AllSpeakers =
        [
            .. exercise.Speakers
                .Concat(exercise.Segments
                    .Where(segment => segment.Speaker != Speaker.NarratorId)
                    .Select(segment => new Speaker(segment.Speaker, segment.Speaker, Gender.Unknown)))
                .Append(new Speaker(Speaker.NarratorId, "Narrator", Gender.Unknown))
                .DistinctBy(speaker => speaker.Id)
                .OrderBy(speaker => speaker.IsNarrator)
                .Select(speaker => new EditedSpeaker(speaker)),
        ];
        People = [.. AllSpeakers.Where(speaker => !speaker.Original.IsNarrator)];
        Lines =
        [
            .. exercise.Segments.Select(segment => new EditedLine(
                segment, AllSpeakers, AllSpeakers.First(speaker => speaker.Original.Id == segment.Speaker))),
        ];
    }

    public static IReadOnlyList<Gender> Genders { get; } = [Gender.Female, Gender.Male, Gender.Unknown];

    public string JsonPath { get; }

    public IReadOnlyList<EditedSpeaker> AllSpeakers { get; }

    /// <summary>The speakers without the narrator, who has no name or gender to correct.</summary>
    public IReadOnlyList<EditedSpeaker> People { get; }

    public IReadOnlyList<EditedLine> Lines { get; }

    public bool HasChanges =>
        People.Any(speaker => speaker.Name != speaker.Original.Name || speaker.Gender != speaker.Original.Gender)
        || Lines.Any(line => line.Text != line.Original.Text || line.Speaker.Original.Id != line.Original.Speaker);

    /// <summary>The ids of the speakers whose gender the user changed.</summary>
    public IReadOnlyList<string> SpeakersWithNewGender =>
        [.. People.Where(speaker => speaker.Gender != speaker.Original.Gender).Select(speaker => speaker.Original.Id)];

    /// <summary>The changed exercise. Empty lines are left out.</summary>
    /// <param name="error">Why it can't be saved, for the user.</param>
    /// <returns><c>null</c> when it can't be saved.</returns>
    public ExerciseDocument? Build(out string error)
    {
        error = string.Empty;
        if (People.Any(speaker => string.IsNullOrWhiteSpace(speaker.Name)))
        {
            error = "Enter a name for every speaker.";
            return null;
        }

        List<Segment> segments =
        [
            .. Lines
                .Where(line => !string.IsNullOrWhiteSpace(line.Text))
                .Select(line => new Segment(line.Speaker.Original.Id, line.Text.Trim())),
        ];
        if (segments.Count == 0)
        {
            error = "The exercise needs at least one line of text. To remove the whole exercise, delete it in the list.";
            return null;
        }

        var exercise = new ExerciseDocument
        {
            SourcePdf = _exercise.SourcePdf,
            Title = _exercise.Title,
            Model = _exercise.Model,
            CreatedAt = _exercise.CreatedAt,
            Language = _exercise.Language,
            Speakers =
            [
                .. AllSpeakers
                    .Where(speaker => !speaker.Original.IsNarrator
                        || _exercise.Speakers.Contains(speaker.Original)
                        || segments.Any(segment => segment.Speaker == Speaker.NarratorId))
                    .Select(speaker => speaker.Original with { Name = speaker.Name.Trim(), Gender = speaker.Gender }),
            ],
            Segments = segments,
        };

        var characters = InputLimitsValidator.CheckText(exercise.FullText);
        if (!characters.IsValid)
        {
            error = $"The text has {characters.Actual} characters. The limit is {characters.Limit}.";
            return null;
        }

        return exercise;
    }
}

/// <summary>A speaker in the editor.</summary>
public sealed partial class EditedSpeaker(Speaker original) : ObservableObject
{
    public Speaker Original { get; } = original;

    [ObservableProperty]
    public partial string Name { get; set; } = original.Name;

    [ObservableProperty]
    public partial Gender Gender { get; set; } = original.Gender;
}

/// <summary>A line in the editor.</summary>
/// <param name="speakers">The speakers the user can choose for this line.</param>
public sealed partial class EditedLine(Segment original, IReadOnlyList<EditedSpeaker> speakers, EditedSpeaker speaker) : ObservableObject
{
    public Segment Original { get; } = original;

    public IReadOnlyList<EditedSpeaker> Speakers { get; } = speakers;

    [ObservableProperty]
    public partial EditedSpeaker Speaker { get; set; } = speaker;

    [ObservableProperty]
    public partial string Text { get; set; } = original.Text;
}
