using System;
using System.IO;
using System.Media;

namespace PixelBot;

/// <summary>
/// Sintetizzatore audio leggero 100% nativo in RAM:
/// sostituisce i rumorosi Console.Beep / SystemSounds con toni morbidi, caldi e a basso volume.
/// </summary>
internal static class SoftSound
{
    private const int SampleRate = 44100;
    private static readonly object PlayLock = new();

    private static readonly MemoryStream StreamClick    = new(BuildSequence(new[] { (440.0, 55, 0.09) }), writable: false);
    private static readonly MemoryStream StreamReady    = new(BuildSequence(new[] { (440.0, 65, 0.10), (554.37, 90, 0.10) }), writable: false);
    private static readonly MemoryStream StreamComplete = new(BuildSequence(new[] { (440.0, 75, 0.10), (554.37, 80, 0.11), (659.25, 135, 0.11) }), writable: false);
    private static readonly MemoryStream StreamStop     = new(BuildSequence(new[] { (392.0, 65, 0.09), (329.63, 100, 0.09) }), writable: false);

    private static readonly SoundPlayer PlayerClick    = new(StreamClick);
    private static readonly SoundPlayer PlayerReady    = new(StreamReady);
    private static readonly SoundPlayer PlayerComplete = new(StreamComplete);
    private static readonly SoundPlayer PlayerStop     = new(StreamStop);

    public static void PlayClick()    => PlayAsync(PlayerClick, StreamClick);
    public static void PlayReady()    => PlayAsync(PlayerReady, StreamReady);
    public static void PlayComplete() => PlayAsync(PlayerComplete, StreamComplete);
    public static void PlayStop()     => PlayAsync(PlayerStop, StreamStop);

    private static void PlayAsync(SoundPlayer player, MemoryStream stream)
    {
        try
        {
            lock (PlayLock)
            {
                stream.Position = 0;
                player.Play();
            }
        }
        catch
        {
            // Ignora silenziosamente se non è presente una periferica audio attiva
        }
    }

    private static byte[] BuildSequence((double FreqHz, int DurationMs, double Volume)[] notes)
    {
        int totalSamples = 0;
        foreach (var n in notes)
            totalSamples += (SampleRate * n.DurationMs) / 1000;

        int dataSize = totalSamples * 2;
        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms);

        // Header RIFF / WAVE PCM 16-bit mono 44.1kHz
        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);               // PCM
        bw.Write((short)1);               // Mono
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);         // ByteRate
        bw.Write((short)2);               // BlockAlign
        bw.Write((short)16);              // BitsPerSample
        bw.Write("data"u8);
        bw.Write(dataSize);

        foreach (var (freq, durMs, vol) in notes)
        {
            int count = (SampleRate * durMs) / 1000;
            int attack = Math.Min(count / 4, (SampleRate * 12) / 1000);   // 12ms fade-in morbido
            int release = Math.Min(count / 2, (SampleRate * 45) / 1000);  // fino a 45ms fade-out dolce

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                double env = 1.0;

                if (attack > 0 && i < attack)
                {
                    env = 0.5 - 0.5 * Math.Cos(Math.PI * i / attack);
                }
                else if (release > 0 && i >= count - release)
                {
                    int rem = count - 1 - i;
                    env = 0.5 - 0.5 * Math.Cos(Math.PI * rem / release);
                }

                // Onda sinusoidale calda con leggero armonico morbido
                double wave = 0.90 * Math.Sin(2.0 * Math.PI * freq * t)
                            + 0.10 * Math.Sin(4.0 * Math.PI * freq * t);

                double sampleVal = Math.Clamp(wave * env * vol, -1.0, 1.0);
                short pcm = (short)Math.Round(sampleVal * short.MaxValue);
                bw.Write(pcm);
            }
        }

        return ms.ToArray();
    }
}
