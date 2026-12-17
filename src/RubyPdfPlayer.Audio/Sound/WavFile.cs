using System.Buffers.Binary;

namespace RubyPdfPlayer.Audio.Sound;

/// <summary>Reads and writes WAV data in the format of <see cref="PcmFormat"/>.</summary>
public static class WavFile
{
    private const int HeaderSize = 44;

    public static byte[] Write(ReadOnlySpan<byte> samples)
    {
        var wav = new byte[HeaderSize + samples.Length];
        var header = wav.AsSpan(0, HeaderSize);
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], HeaderSize - 8 + samples.Length);
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], PcmFormat.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], PcmFormat.BytesPerSecond);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], PcmFormat.BytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], PcmFormat.BytesPerSample * 8);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], samples.Length);
        samples.CopyTo(wav.AsSpan(HeaderSize));
        return wav;
    }

    /// <exception cref="InvalidDataException">The data is not a WAV file in the expected format.</exception>
    public static byte[] ReadSamples(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 12 || !wav[..4].SequenceEqual("RIFF"u8) || !wav[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("It is not a WAV file.");
        }

        var formatFound = false;
        var rest = wav[12..];
        while (rest.Length >= 8)
        {
            var id = rest[..4];
            var size = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]), (uint)(rest.Length - 8));
            var content = rest.Slice(8, size);
            if (id.SequenceEqual("fmt "u8))
            {
                formatFound = size >= 16
                    && BinaryPrimitives.ReadInt16LittleEndian(content) == 1
                    && BinaryPrimitives.ReadInt16LittleEndian(content[2..]) == 1
                    && BinaryPrimitives.ReadInt32LittleEndian(content[4..]) == PcmFormat.SampleRate
                    && BinaryPrimitives.ReadInt16LittleEndian(content[14..]) == PcmFormat.BytesPerSample * 8;
                if (!formatFound)
                {
                    throw new InvalidDataException("The WAV format is not 24 kHz, 16 bit, mono.");
                }
            }
            else if (id.SequenceEqual("data"u8))
            {
                return formatFound && size > 0
                    ? content[..(size - (size % PcmFormat.BytesPerSample))].ToArray()
                    : throw new InvalidDataException("The WAV file has no sound.");
            }

            // Chunks start at even positions.
            rest = rest[Math.Min(rest.Length, 8 + size + (size % 2))..];
        }

        throw new InvalidDataException("The WAV file has no sound.");
    }
}
