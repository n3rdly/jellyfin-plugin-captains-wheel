using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.SpinMotion;

namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// Creates the sound of a spin: a tick for every peg that passes the pointer, and two notes for the
/// winner.
/// </summary>
internal static class SpinSound
{
    private const int SampleRate = 48000;
    private const int BytesPerSample = 2;

    /// <summary>
    /// Creates the sound.
    /// </summary>
    /// <param name="stop">The position at which the wheel stops.</param>
    /// <returns>The content of a WAV file.</returns>
    public static byte[] CreateWav(double stop)
    {
        var samples = new float[(int)(TotalSeconds * SampleRate)];

        for (var peg = 0.5; peg < stop; peg++)
        {
            AddNote(samples, at: GetTime(peg, stop), frequency: 1700, length: 0.018, volume: 0.22);
        }

        AddNote(samples, at: RevealAt, frequency: 660, length: 0.9, volume: 0.2);
        AddNote(samples, at: RevealAt + 0.15, frequency: 990, length: 1.3, volume: 0.2);
        return ToWav(samples);
    }

    // Mixes a decaying tone into the samples.
    private static void AddNote(float[] samples, double at, double frequency, double length, double volume)
    {
        const double DecayRate = -6;
        var start = (int)(at * SampleRate);
        for (var i = 0; i < length * SampleRate && start + i < samples.Length; i++)
        {
            var wave = Math.Sin(2 * Math.PI * frequency * i / SampleRate);
            samples[start + i] += (float)(volume * wave * Math.Exp(DecayRate * i / (length * SampleRate)));
        }
    }

    // Mono, 16 bits per sample.
    private static byte[] ToWav(float[] samples)
    {
        const int RemainingHeaderSize = 36; // after the field that holds the file size
        const int Amplitude = 32000; // leaves a little headroom below the 16-bit maximum
        var dataBytes = samples.Length * BytesPerSample;

        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        writer.Write("RIFF"u8);
        writer.Write(RemainingHeaderSize + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16); // size of the format chunk
        writer.Write((short)1); // PCM
        writer.Write((short)1); // channels
        writer.Write(SampleRate);
        writer.Write(SampleRate * BytesPerSample); // bytes per second
        writer.Write((short)BytesPerSample);
        writer.Write((short)(8 * BytesPerSample)); // bits per sample
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples)
        {
            writer.Write((short)(Math.Clamp(sample, -1, 1) * Amplitude));
        }

        return memory.ToArray();
    }
}
