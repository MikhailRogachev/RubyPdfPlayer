using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A model in the model list. An unavailable model has no ID or no API key and can't be selected.</summary>
public sealed record ModelOption(LlmModel Model, bool IsAvailable)
{
    public string Name => Model.DisplayName;
}
