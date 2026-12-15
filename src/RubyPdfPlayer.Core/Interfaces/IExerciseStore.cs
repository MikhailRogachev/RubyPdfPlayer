using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Saves and loads exercise JSON files, one per PDF.</summary>
public interface IExerciseStore
{
    /// <summary>The JSON file path for a PDF: <c>Lektion5.pdf</c> → <c>&lt;folder&gt;\Lektion5.json</c>.</summary>
    string GetPath(string pdfPath);

    /// <summary>Whether a JSON file already exists for this PDF.</summary>
    bool Exists(string pdfPath);

    /// <summary>Saves the exercise, replacing any existing file, and returns its path.</summary>
    string Save(ExerciseDocument exercise);

    /// <summary>Loads an exercise file.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid exercise.</exception>
    ExerciseDocument Load(string jsonPath);
}
