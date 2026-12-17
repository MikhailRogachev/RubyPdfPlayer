using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Saves and loads exercise JSON files, one per PDF and language.</summary>
public interface IExerciseStore
{
    /// <summary>The JSON file path for a PDF and language: <c>Lektion5.pdf</c>, German → <c>&lt;folder&gt;\Lektion5.de.json</c>.</summary>
    string GetPath(string pdfPath, ExerciseLanguage language);

    /// <summary>Whether a JSON file already exists for this PDF and language.</summary>
    bool Exists(string pdfPath, ExerciseLanguage language);

    /// <summary>Saves the exercise, replacing any existing file, and returns its path.</summary>
    string Save(ExerciseDocument exercise);

    /// <summary>Saves a changed exercise to the file it was loaded from.</summary>
    /// <exception cref="IOException">The file can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the file.</exception>
    void Update(string jsonPath, ExerciseDocument exercise);

    /// <summary>
    /// Lists all saved exercises. A damaged file doesn't stop it. Audio settings (<c>*.audio.json</c>) are not exercises.
    /// </summary>
    /// <exception cref="IOException">The folder can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the folder.</exception>
    ExerciseList List();

    /// <summary>Loads an exercise file.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid exercise.</exception>
    ExerciseDocument Load(string jsonPath);
}
