using System.IO;
using Microsoft.VisualBasic.FileIO;

namespace RubyPdfPlayer.UI.Services;

/// <summary>The Recycle Bin of Windows.</summary>
public sealed class RecycleBin : IRecycleBin
{
    public void Delete(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        catch (OperationCanceledException ex)
        {
            // The user closed an error dialog of Windows.
            throw new IOException("The file was not deleted.", ex);
        }
    }
}
