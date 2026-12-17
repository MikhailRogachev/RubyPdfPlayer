namespace RubyPdfPlayer.Audio.Sound;

/// <summary>Joins sentences to one audio, with silence after every sentence so the user can repeat it.</summary>
public static class AudioComposer
{
    public static byte[] Compose(IReadOnlyCollection<byte[]> sentences, int secondsBetweenSentences)
    {
        ArgumentNullException.ThrowIfNull(sentences);
        ArgumentOutOfRangeException.ThrowIfNegative(secondsBetweenSentences);

        // Zeros are silence.
        var silence = secondsBetweenSentences * PcmFormat.BytesPerSecond;
        var samples = new byte[sentences.Sum(sentence => sentence.Length + silence)];
        var position = 0;
        foreach (var sentence in sentences)
        {
            sentence.CopyTo(samples, position);
            position += sentence.Length + silence;
        }

        return samples;
    }
}
