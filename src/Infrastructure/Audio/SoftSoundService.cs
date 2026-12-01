using System;
using System.IO;
using System.Media;
using PixelBot.Core.Interfaces;

namespace PixelBot.Infrastructure.Audio;

/// <summary>
/// Sintetizzatore audio leggero 100% nativo in RAM con toni sinusoidali morbidi a basso volume.
/// </summary>
internal sealed class SoftSoundService : ISoundService
{
    private const int SampleRate = 44100;
    private readonly object _playLock = new();

    private readonly MemoryStream _streamClick;
    private readonly MemoryStream _streamReady;
    private readonly MemoryStream _streamComplete;
    private readonly MemoryStream _streamStop;

    private readonly SoundPlayer _playerClick;
    private readonly SoundPlayer _playerReady;
    private readonly SoundPlayer _playerComplete;
    private readonly SoundPlayer _playerStop;

    public SoftSoundService()
    {
        _streamClick    = new MemoryStream(BuildSequence(new[] { (440.0, 55, 0.09) }), writable: false);
        _streamReady    = new MemoryStream(BuildSequence(new[] { (440.0, 65, 0.10), (554.37, 90, 0.10) }), writable: false);
        _streamComplete = new MemoryStream(BuildSequence(new[] { (440.0, 75, 0.10), (554.37, 80, 0.11), (659.25, 135, 0.11) }), writable: false);
        _streamStop     = new MemoryStream(BuildSequence(new[] { (392.0, 65, 0.09), (329.63, 100, 0.09) }), writable: false);

        _playerClick    = new SoundPlayer(_streamClick);
        _playerReady    = new SoundPlayer(_streamReady);
        _playerComplete = new SoundPlayer(_streamComplete);
        _playerStop     = new SoundPlayer(_streamStop);
    }

    public void PlayClick()    => PlayAsync(_playerClick, _streamClick);
    public void PlayReady()    => PlayAsync(_playerReady, _streamReady);
    public void PlayComplete() => PlayAsync(_playerComplete, _streamComplete);
    public void PlayStop()     => PlayAsync(_playerStop, _streamStop);

    private void PlayAsync(SoundPlayer player, MemoryStream stream)
    {
        try
        {
            lock (_playLock)
            {
                stream.Position = 0;
                player.Play();
            }
        }
        catch
        {
            // Ignora se non è presente una periferica audio attiva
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

        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataSize);

        foreach (var (freq, durMs, vol) in notes)
        {
            int count = (SampleRate * durMs) / 1000;
            int attack = Math.Min(count / 4, (SampleRate * 12) / 1000);
            int release = Math.Min(count / 2, (SampleRate * 45) / 1000);

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                double env = 1.0;

                if (attack > 0 && i < attack)
                    env = 0.5 - 0.5 * Math.Cos(Math.PI * i / attack);
                else if (release > 0 && i >= count - release)
                    env = 0.5 - 0.5 * Math.Cos(Math.PI * (count - 1 - i) / release);

                double wave = 0.90 * Math.Sin(2.0 * Math.PI * freq * t)
                            + 0.10 * Math.Sin(4.0 * Math.PI * freq * t);

                short pcm = (short)Math.Round(Math.Clamp(wave * env * vol, -1.0, 1.0) * short.MaxValue);
                bw.Write(pcm);
            }
        }

        return ms.ToArray();
    }
}
