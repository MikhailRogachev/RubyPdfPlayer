using System.Text.Json;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.LLM.Client.Recognition;

/// <summary>The part of the exercise the model returns, following <see cref="ExerciseResponseSchema"/>.</summary>
public sealed class LlmExerciseResponse
{
    /// <summary>The value the model uses for a PDF without text in the language the user chose.</summary>
    public const string OtherLanguage = "other";

    public string Language { get; set; } = string.Empty;

    public List<Speaker> Speakers { get; set; } = [];

    public List<Segment> Segments { get; set; } = [];

    /// <summary>
    /// Parses and checks the model's JSON: a known language, unique speaker ids, at least one segment
    /// (unless the language is "other"), and every segment pointing to a known speaker.
    /// </summary>
    /// <exception cref="InvalidDataException">The JSON doesn't match the exercise format; the message says why.</exception>
    public static LlmExerciseResponse Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("The model returned an empty answer.");
        }

        LlmExerciseResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<LlmExerciseResponse>(json, ExerciseJson.Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"The model's answer is not valid JSON in the exercise format: {ex.Message}", ex);
        }

        if (response is null)
        {
            throw new InvalidDataException("The model returned an empty answer.");
        }

        response.Language = response.Language?.Trim().ToLowerInvariant() ?? string.Empty;
        response.Speakers ??= [];
        response.Segments ??= [];

        if (response.Language == OtherLanguage)
        {
            return response;
        }

        if (!TryGetLanguage(response.Language, out _))
        {
            throw new InvalidDataException($"The model returned an unknown language \"{response.Language}\".");
        }

        if (response.Speakers.Any(s => s is null || string.IsNullOrWhiteSpace(s.Id))
            || response.Segments.Any(s => s is null || s.Text is null))
        {
            throw new InvalidDataException("The model returned a speaker without an id or a segment without text.");
        }

        var duplicate = response.Speakers.GroupBy(s => s.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"The model returned the speaker id \"{duplicate.Key}\" twice.");
        }

        if (response.Segments.Count == 0)
        {
            throw new InvalidDataException("The model found no text in the PDF.");
        }

        var ids = response.Speakers.Select(s => s.Id).ToHashSet();
        var unknown = response.Segments.FirstOrDefault(s => !ids.Contains(s.Speaker));
        if (unknown is not null)
        {
            throw new InvalidDataException($"A segment refers to the unknown speaker \"{unknown.Speaker}\".");
        }

        return response;
    }

    public static bool TryGetLanguage(string code, out ExerciseLanguage language)
    {
        switch (code)
        {
            case "de": language = ExerciseLanguage.De; return true;
            case "en": language = ExerciseLanguage.En; return true;
            case "ru": language = ExerciseLanguage.Ru; return true;
            default: language = default; return false;
        }
    }
}
