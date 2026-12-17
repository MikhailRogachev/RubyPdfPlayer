namespace RubyPdfPlayer.UI.Services;

/// <summary>Shows files in Windows Explorer.</summary>
public interface IFileExplorer
{
    /// <summary>Opens the folder of the file and selects the file.</summary>
    /// <returns><c>false</c> when Windows Explorer can't be started.</returns>
    bool ShowFile(string path);
}
