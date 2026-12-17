namespace RubyPdfPlayer.Core.Settings;

/// <summary>The application's files in the user's profile folder.</summary>
public static class AppFolders
{
    /// <summary><c>%USERPROFILE%\.rubypdfplayer</c></summary>
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".rubypdfplayer");

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\settings.json</c></summary>
    public static string SettingsFile { get; } = Path.Combine(Root, "settings.json");

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\prompt.json</c></summary>
    public static string PromptFile { get; } = Path.Combine(Root, "prompt.json");

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\exercises</c>: one JSON file per PDF and language.</summary>
    public static string ExercisesFolder { get; } = Path.Combine(Root, "exercises");

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\audio</c>: one MP3 file per PDF and language.</summary>
    public static string AudioFolder { get; } = Path.Combine(Root, "audio");

    /// <summary><c>%USERPROFILE%\.rubypdfplayer\logs</c>: one log file per day.</summary>
    public static string LogsFolder { get; } = Path.Combine(Root, "logs");
}
