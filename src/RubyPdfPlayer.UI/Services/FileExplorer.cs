using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Starts Windows Explorer.</summary>
public sealed class FileExplorer(ILogger<FileExplorer> logger) : IFileExplorer
{
    public bool ShowFile(string path)
    {
        try
        {
            // The quotes are needed for spaces and commas in the name.
            using var process = Process.Start("explorer.exe", $"/select,\"{path}\"");
            return true;
        }
        catch (Win32Exception ex)
        {
            logger.LogError(ex, "Windows Explorer can't be started for {Path}", path);
            return false;
        }
    }
}
