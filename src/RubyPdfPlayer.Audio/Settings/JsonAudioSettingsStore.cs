using System.Text.Json;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;

namespace RubyPdfPlayer.Audio.Settings;

/// <summary>Stores the audio settings next to the exercise file: <c>Lektion5.de.json</c> → <c>Lektion5.de.audio.json</c>.</summary>
public sealed class JsonAudioSettingsStore(IExerciseStore exerciseStore, ILogger<JsonAudioSettingsStore> logger)
    : IAudioSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public string GetPath(ExerciseDocument exercise) =>
        Path.ChangeExtension(exerciseStore.GetPath(exercise.SourcePdf, exercise.Language), ".audio.json");

    public AudioSettings Load(ExerciseDocument exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);

        var settings = Read(GetPath(exercise)) ?? new AudioSettings();
        settings.Normalize();
        settings.Voices = VoiceAssigner.Assign(exercise.Speakers, settings.Voices);
        return settings;
    }

    public bool Save(ExerciseDocument exercise, AudioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(settings);

        var path = GetPath(exercise);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tempPath = path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The audio settings {Path} can't be saved", path);
            return false;
        }
    }

    private AudioSettings? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AudioSettings>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The audio settings {Path} can't be read. The defaults are used", path);
            return null;
        }
    }
}
