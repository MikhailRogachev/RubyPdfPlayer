namespace RubyPdfPlayer.Audio.Speech;

/// <summary>
/// Keeps the generated sentences in memory, so listening again, or saving after listening, costs nothing.
/// When it is full, the oldest sentences are removed.
/// </summary>
public sealed class SentenceCache(long maxBytes)
{
    /// <summary>About an hour of audio.</summary>
    public const long DefaultMaxBytes = 200_000_000;

    private readonly Lock _lock = new();
    private readonly Dictionary<SpeechRequest, byte[]> _sentences = [];
    private readonly Queue<SpeechRequest> _order = [];
    private long _bytes;

    public SentenceCache()
        : this(DefaultMaxBytes)
    {
    }

    public byte[]? Find(SpeechRequest request)
    {
        lock (_lock)
        {
            return _sentences.GetValueOrDefault(request);
        }
    }

    public void Add(SpeechRequest request, byte[] samples)
    {
        lock (_lock)
        {
            if (!_sentences.TryAdd(request, samples))
            {
                return;
            }

            _order.Enqueue(request);
            _bytes += samples.Length;
            while (_bytes > maxBytes && _order.Count > 1)
            {
                _sentences.Remove(_order.Dequeue(), out var removed);
                _bytes -= removed!.Length;
            }
        }
    }
}
