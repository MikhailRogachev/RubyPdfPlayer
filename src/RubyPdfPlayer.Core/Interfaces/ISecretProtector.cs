using System.Security.Cryptography;

namespace RubyPdfPlayer.Core.Interfaces;

/// <summary>Encrypts the API keys in the settings file. Implemented with Windows in the UI project.</summary>
public interface ISecretProtector
{
    /// <exception cref="CryptographicException">The text can't be encrypted.</exception>
    string Protect(string text);

    /// <exception cref="CryptographicException">It was encrypted by another user or on another PC, or it is damaged.</exception>
    string Unprotect(string protectedText);
}
