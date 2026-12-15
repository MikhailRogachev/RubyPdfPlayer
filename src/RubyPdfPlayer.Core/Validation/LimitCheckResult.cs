namespace RubyPdfPlayer.Core.Validation;

/// <summary>The outcome of checking a value against an input limit.</summary>
/// <param name="Violation">The limit that was exceeded, or <see cref="LimitViolation.None"/>.</param>
/// <param name="Actual">The measured value: pages or characters.</param>
/// <param name="Limit">The maximum allowed value.</param>
public sealed record LimitCheckResult(LimitViolation Violation, int Actual, int Limit)
{
    public bool IsValid => Violation == LimitViolation.None;
}
