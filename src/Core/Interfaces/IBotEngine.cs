using System;

namespace PixelBot.Core.Interfaces;

internal interface IBotEngine
{
    bool IsRunning { get; }
    event Action<int, int, string>? ProgressChanged;
    event Action<string, bool>? Finished;

    void StartTargeted(IntPtr gameHwnd, string speedPreset);
    void Stop();
}
