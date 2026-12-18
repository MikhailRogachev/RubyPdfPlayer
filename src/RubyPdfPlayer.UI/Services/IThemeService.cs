using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Changes the look of all windows.</summary>
public interface IThemeService
{
    /// <summary>Works at once, also for windows that are open.</summary>
    void Apply(AppTheme theme);
}
