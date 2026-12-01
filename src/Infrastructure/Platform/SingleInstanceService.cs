using System;
using System.Threading;

namespace PixelBot.Infrastructure.Platform;

/// <summary>
/// Garantisce un'unica istanza attiva e risveglia la finestra nascosta quando l'utente clicca sull'icona dell'app.
/// </summary>
internal sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = "PixelBot_SingleInstance_Mutex_v26";
    private const string ShowWindowEventName = "PixelBot_ShowWindow_Event_v26";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private Thread? _listenerThread;
    private volatile bool _disposed;

    public bool TryAcquireOrSignalExisting()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew)
            return true;

        try
        {
            using var existingEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
            existingEvent.Set();
        }
        catch { }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public void StartWakeupListener(Action onWakeup)
    {
        try
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
            _listenerThread = new Thread(() =>
            {
                while (!_disposed)
                {
                    try
                    {
                        if (_showEvent != null && _showEvent.WaitOne())
                        {
                            if (_disposed) break;
                            onWakeup();
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            })
            {
                IsBackground = true
            };
            _listenerThread.Start();
        }
        catch { }
    }

    public void Dispose()
    {
        _disposed = true;
        try { _showEvent?.Set(); } catch { }
        try { _showEvent?.Dispose(); } catch { }
        try { _mutex?.ReleaseMutex(); } catch { }
        try { _mutex?.Dispose(); } catch { }
    }
}
