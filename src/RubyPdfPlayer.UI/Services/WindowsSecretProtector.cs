using System.Security.Cryptography;
using System.Text;
using RubyPdfPlayer.Core.Interfaces;

namespace RubyPdfPlayer.UI.Services;

/// <summary>
/// Encrypts with the data protection of Windows (DPAPI): only the same Windows user on the same PC can decrypt it.
/// </summary>
public sealed class WindowsSecretProtector : ISecretProtector
{
    public string Protect(string text) => Convert.ToBase64String(
        ProtectedData.Protect(Encoding.UTF8.GetBytes(text), optionalEntropy: null, DataProtectionScope.CurrentUser));

    public string Unprotect(string protectedText)
    {
        byte[] data;
        try
        {
            data = Convert.FromBase64String(protectedText);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException("The encrypted key is damaged.", ex);
        }

        return Encoding.UTF8.GetString(
            ProtectedData.Unprotect(data, optionalEntropy: null, DataProtectionScope.CurrentUser));
    }
}
