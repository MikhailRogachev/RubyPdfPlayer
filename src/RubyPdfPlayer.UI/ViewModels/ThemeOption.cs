using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>A choice for the appearance in the settings window.</summary>
public sealed record ThemeOption(AppTheme Theme, string Name)
{
    public static IReadOnlyList<ThemeOption> All { get; } =
    [
        new(AppTheme.System, "Follow Windows"),
        new(AppTheme.Light, "Light"),
        new(AppTheme.Dark, "Dark"),
    ];
}
