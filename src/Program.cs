using System;
using System.Threading;
using System.Windows.Forms;

namespace PixelBot;

internal static class Program
{
    private static Mutex? _mutex;

    [STAThread]
    private static void Main()
    {
        _mutex = new Mutex(true, "PixelBot_SingleInstance_Mutex_v26", out bool createdNew);
        if (!createdNew)
        {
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
