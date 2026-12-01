using System;
using System.Threading;
using System.Windows.Forms;

namespace PixelBot;

internal static class Program
{
    public const string ShowWindowEventName = "PixelBot_ShowWindow_Event_v26";
    private static Mutex? _mutex;

    [STAThread]
    private static void Main()
    {
        _mutex = new Mutex(true, "PixelBot_SingleInstance_Mutex_v26", out bool createdNew);
        if (!createdNew)
        {
            // Se PixelBot è già avviato (anche se nascosto!), risveglia e mostra subito la finestra esistente
            try
            {
                using var showEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
                showEvent.Set();
            }
            catch { }
            return;
        }

        NativeMethods.timeBeginPeriod(1);
        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
        finally
        {
            NativeMethods.timeEndPeriod(1);
            _mutex.ReleaseMutex();
        }
    }
}
