namespace RubyPdfPlayer.Core.Validation;

/// <summary>Which input limit, if any, was exceeded.</summary>
public enum LimitViolation
{
    None,
    TooManyPages,
    TooManyCharacters,
}
