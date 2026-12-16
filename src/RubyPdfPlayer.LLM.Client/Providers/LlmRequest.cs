using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.LLM.Client.Providers;

/// <summary>One PDF recognition request, the same for every provider.</summary>
/// <param name="ModelId">The provider's model name, e.g. <c>claude-opus-5-5</c>.</param>
/// <param name="ApiKey">The provider's API key. Never logged.</param>
/// <param name="PdfBytes">The PDF file contents.</param>
/// <param name="SystemPrompt">The instructions, from <c>prompt.json</c>.</param>
/// <param name="UserPrompt">The request sent next to the PDF, from <c>prompt.json</c>.</param>
/// <param name="MaxOutputTokens">The most tokens the model may write, including its thinking, from the model's settings.</param>
public sealed record LlmRequest(
    string ModelId, string ApiKey, byte[] PdfBytes, string SystemPrompt, string UserPrompt,
    int MaxOutputTokens = LlmModel.DefaultMaxOutputTokens)
{
    /// <summary>Never prints the key or the PDF bytes.</summary>
    public override string ToString() => $"LlmRequest {{ ModelId = {ModelId}, PdfBytes = {PdfBytes.Length} bytes }}";
}

/// <summary>The model's answer: the JSON text, or why the model declined.</summary>
public sealed record LlmResponse(string? Json, string? RefusalReason)
{
    public bool IsRefused => RefusalReason is not null;

    public static LlmResponse FromJson(string json) => new(json, null);

    public static LlmResponse Refused(string reason) => new(null, reason);
}
