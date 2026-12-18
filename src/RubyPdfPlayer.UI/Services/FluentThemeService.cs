using System.Windows;
using RubyPdfPlayer.Core.Settings;

// ThemeMode is still marked as experimental in .NET 10. It is used only in this file:
// check the windows again before moving to a newer .NET version.
#pragma warning disable WPF0001

namespace RubyPdfPlayer.UI.Services;

/// <summary>Uses the Windows 11 style ("Fluent") that is part of WPF, with the accent color of Windows.</summary>
public sealed class FluentThemeService : IThemeService
{
    public void Apply(AppTheme theme) => Application.Current.ThemeMode = theme switch
    {
        AppTheme.Light => ThemeMode.Light,
        AppTheme.Dark => ThemeMode.Dark,
        _ => ThemeMode.System,
    };
}
