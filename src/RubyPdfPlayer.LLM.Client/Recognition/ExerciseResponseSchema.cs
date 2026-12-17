using System.Text.Json;

namespace RubyPdfPlayer.LLM.Client.Recognition;

/// <summary>
/// The JSON schema both providers must follow. The application adds <c>sourcePdf</c>, <c>model</c>
/// and <c>createdAt</c> itself; the model returns only what it recognizes.
/// <c>language</c> is <c>other</c> when the PDF has no text in the language the user chose.
/// </summary>
public static class ExerciseResponseSchema
{
    public const string Json = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["language", "speakers", "segments"],
          "properties": {
            "language": { "type": "string", "enum": ["de", "en", "ru", "other"] },
            "speakers": {
              "type": "array",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["id", "name", "gender"],
                "properties": {
                  "id": { "type": "string" },
                  "name": { "type": "string" },
                  "gender": { "type": "string", "enum": ["female", "male", "unknown"] }
                }
              }
            },
            "segments": {
              "type": "array",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["speaker", "text"],
                "properties": {
                  "speaker": { "type": "string" },
                  "text": { "type": "string" }
                }
              }
            }
          }
        }
        """;

    /// <summary>The schema's top-level properties, as the Anthropic SDK expects them.</summary>
    public static Dictionary<string, JsonElement> AsDictionary() =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Json)!;

    public static JsonElement AsElement() => JsonDocument.Parse(Json).RootElement.Clone();
}
