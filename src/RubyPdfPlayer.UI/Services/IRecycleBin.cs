using System.IO;

namespace RubyPdfPlayer.UI.Services;

/// <summary>Deletes files so that the user can get them back.</summary>
public interface IRecycleBin
{
    /// <summary>Moves a file to the Recycle Bin. A file that doesn't exist is ignored.</summary>
    /// <exception cref="IOException">The file can't be moved.</exception>
    /// <exception cref="UnauthorizedAccessException">The user has no access to the file.</exception>
    void Delete(string path);
}
