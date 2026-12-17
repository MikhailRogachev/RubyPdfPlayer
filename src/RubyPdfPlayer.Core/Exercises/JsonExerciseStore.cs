using System.Text.Json;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Core.Exercises;

/// <summary>Stores exercise files as JSON in one folder.</summary>
public sealed class JsonExerciseStore(string folder) : IExerciseStore
{
    public string Folder { get; } = string.IsNullOrWhiteSpace(folder)
        ? throw new ArgumentException("The exercises folder path is empty.", nameof(folder))
        : folder;

    /// <summary>Uses <see cref="AppFolders.ExercisesFolder"/>.</summary>
    public JsonExerciseStore()
        : this(AppFolders.ExercisesFolder)
    {
    }

    public string GetPath(string pdfPath, ExerciseLanguage language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pdfPath);

        var name = Path.GetFileNameWithoutExtension(pdfPath);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("The PDF path has no file name.", nameof(pdfPath));
        }

        return Path.Combine(Folder, $"{name}.{language.ToCode()}.json");
    }

    public bool Exists(string pdfPath, ExerciseLanguage language) => File.Exists(GetPath(pdfPath, language));

    public string Save(ExerciseDocument exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);

        var path = GetPath(exercise.SourcePdf, exercise.Language);
        Directory.CreateDirectory(Folder);
        Update(path, exercise);
        return path;
    }

    public void Update(string jsonPath, ExerciseDocument exercise)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jsonPath);
        ArgumentNullException.ThrowIfNull(exercise);

        // Write to a temporary file first, so Audio never reads a half-written exercise.
        var tempPath = jsonPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(exercise, ExerciseJson.Options));
        File.Move(tempPath, jsonPath, overwrite: true);
    }

    public ExerciseList List()
    {
        if (!Directory.Exists(Folder))
        {
            return new ExerciseList([], []);
        }

        var exercises = new List<ExerciseInfo>();
        var unreadable = new List<string>();
        foreach (var path in Directory.EnumerateFiles(Folder, "*.json"))
        {
            // On Windows the pattern can also match longer extensions, such as .json_old.
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".audio.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                var exercise = Load(path);
                if (string.IsNullOrWhiteSpace(exercise.SourcePdf) || exercise.Segments.Count == 0)
                {
                    unreadable.Add(path);
                    continue;
                }

                exercises.Add(new ExerciseInfo(path, exercise.SourcePdf, exercise.Language, exercise.CreatedAt, exercise.Title));
            }
            catch (FileNotFoundException)
            {
                // Deleted in the meantime.
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                unreadable.Add(path);
            }
        }

        return new ExerciseList(
            [.. exercises
                .OrderByDescending(exercise => exercise.CreatedAt)
                .ThenBy(exercise => exercise.JsonPath, StringComparer.OrdinalIgnoreCase)],
            unreadable);
    }

    public ExerciseDocument Load(string jsonPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jsonPath);

        // Also covers a missing folder, which would otherwise throw DirectoryNotFoundException.
        if (!File.Exists(jsonPath))
        {
            throw new FileNotFoundException("The exercise file was not found.", jsonPath);
        }

        ExerciseDocument? exercise;
        try
        {
            exercise = JsonSerializer.Deserialize<ExerciseDocument>(File.ReadAllText(jsonPath), ExerciseJson.Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"The exercise file is not valid: {jsonPath}", ex);
        }

        if (exercise is null)
        {
            throw new InvalidDataException($"The exercise file is empty: {jsonPath}");
        }

        exercise.Speakers ??= [];
        exercise.Segments ??= [];
        return exercise;
    }
}
