using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A model in the model list. An unavailable model has no ID or no API key and can't be selected.</summary>
/// <param name="Problem">Why it is not available, or <c>null</c>.</param>
public sealed record ModelOption(LlmModel Model, string? Problem)
{
    public static ModelOption Create(LlmModel model, AppSettings settings) => new(
        model,
        settings.IsAvailable(model) ? null
            : string.IsNullOrWhiteSpace(model.Id) ? "no model ID"
            : "no API key");

    public bool IsAvailable => Problem is null;

    public string Name => IsAvailable ? Model.DisplayName : $"{Model.DisplayName} ({Problem})";
}
