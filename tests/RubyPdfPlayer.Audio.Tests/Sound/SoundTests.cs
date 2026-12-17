using RubyPdfPlayer.Audio.Sound;

namespace RubyPdfPlayer.Audio.Tests.Sound;

[TestFixture]
public class SoundTests
{
    [Test]
    public void Wav_WriteThenRead_RoundTrips()
    {
        byte[] samples = [1, 2, 3, 4];

        var wav = WavFile.Write(samples);

        Assert.That(wav, Has.Length.EqualTo(48));
        Assert.That(WavFile.ReadSamples(wav), Is.EqualTo(samples));
    }

    [Test]
    public void Wav_OtherChunksAreSkipped()
    {
        var wav = WavFile.Write([1, 2]).ToList();
        wav.InsertRange(36, [.. "LIST"u8, 3, 0, 0, 0, 9, 9, 9, 0]);

        Assert.That(WavFile.ReadSamples(wav.ToArray()), Is.EqualTo(new byte[] { 1, 2 }));
    }

    [Test]
    public void Wav_NotUsable_Throws()
    {
        var otherRate = WavFile.Write([1, 2]);
        otherRate[24]++;

        Assert.Multiple(() =>
        {
            Assert.Throws<InvalidDataException>(() => WavFile.ReadSamples([]));
            Assert.Throws<InvalidDataException>(() => WavFile.ReadSamples("this is not a wav file"u8));
            Assert.Throws<InvalidDataException>(() => WavFile.ReadSamples(otherRate));
            Assert.Throws<InvalidDataException>(() => WavFile.ReadSamples(WavFile.Write([])));
        });
    }

    [Test]
    public void Compose_AddsSilenceAfterEverySentence()
    {
        var samples = AudioComposer.Compose([[1, 1], [2, 2, 2, 2]], 1);

        Assert.Multiple(() =>
        {
            Assert.That(samples, Has.Length.EqualTo(6 + (2 * PcmFormat.BytesPerSecond)));
            Assert.That(samples[..2], Is.EqualTo(new byte[] { 1, 1 }));
            Assert.That(samples[2..(2 + PcmFormat.BytesPerSecond)], Is.All.Zero);
            Assert.That(samples[(2 + PcmFormat.BytesPerSecond)..][..4], Is.EqualTo(new byte[] { 2, 2, 2, 2 }));
            Assert.That(samples[^1], Is.Zero);
        });
    }

    [Test]
    public void Compose_WithoutPause_OnlyJoins()
    {
        Assert.That(AudioComposer.Compose([[1, 1], [2, 2]], 0), Is.EqualTo(new byte[] { 1, 1, 2, 2 }));
    }
}
