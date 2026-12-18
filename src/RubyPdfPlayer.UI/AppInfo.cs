namespace RubyPdfPlayer.UI;

/// <summary>The name and version the user sees.</summary>
public static class AppInfo
{
    public const string Name = "Pdf Files Player";

    /// <summary>The version from <c>Directory.Build.props</c>, for example "1.0.0".</summary>
    public static string Version { get; } = typeof(AppInfo).Assembly.GetName().Version!.ToString(3);
}
