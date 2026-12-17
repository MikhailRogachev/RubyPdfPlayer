namespace RubyPdfPlayer.Core.Settings;

/// <summary>The outcome of asking a provider whether an API key works.</summary>
/// <param name="Message">For the user. It never contains the key.</param>
public sealed record KeyCheckResult(bool Works, string Message)
{
    /// <summary>The longest time to wait for the answer.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public static KeyCheckResult Success { get; } = new(true, "The key works.");
}
