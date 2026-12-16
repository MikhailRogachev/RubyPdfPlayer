namespace RubyPdfPlayer.Core.Validation;

/// <summary>Why a readable PDF is not accepted.</summary>
public enum UnsupportedPdfReason
{
    /// <summary>The PDF is encrypted, with a password to open it or with restricted permissions.</summary>
    PasswordProtected,

    /// <summary>The PDF has form elements, such as text fields, check boxes or signature fields.</summary>
    HasFormElements,
}

/// <summary>The file is a PDF, but of a kind the application doesn't accept.</summary>
public sealed class UnsupportedPdfException(UnsupportedPdfReason reason, string pdfPath, Exception? innerException = null)
    : Exception($"The PDF is not accepted ({reason}): {pdfPath}", innerException)
{
    public UnsupportedPdfReason Reason { get; } = reason;
}
