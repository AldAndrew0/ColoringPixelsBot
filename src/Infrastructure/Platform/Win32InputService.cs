using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using PixelBot.Core.Interfaces;

namespace PixelBot.Infrastructure.Platform;

internal sealed class Win32InputService : IInputService
{
    private volatile uint _cachedGamePid;

    public void MoveCursorHardware(int x, int y)
    {
        int vx = Win32Native.GetSystemMetrics(Win32Native.SM_XVIRTUALSCREEN);
        int vy = Win32Native.GetSystemMetrics(Win32Native.SM_YVIRTUALSCREEN);
        int vw = Math.Max(1, Win32Native.GetSystemMetrics(Win32Native.SM_CXVIRTUALSCREEN));
        int vh = Math.Max(1, Win32Native.GetSystemMetrics(Win32Native.SM_CYVIRTUALSCREEN));

        int normX = (int)Math.Round(((double)(x - vx) * 65535.0) / Math.Max(1, vw - 1));
        int normY = (int)Math.Round(((double)(y - vy) * 65535.0) / Math.Max(1, vh - 1));

        var inputs = new Win32Native.INPUT[1];
        inputs[0].type = Win32Native.INPUT_MOUSE;
        inputs[0].U.mi.dx = normX;
        inputs[0].U.mi.dy = normY;
        inputs[0].U.mi.dwFlags = Win32Native.MOUSEEVENTF_MOVE | Win32Native.MOUSEEVENTF_ABSOLUTE | Win32Native.MOUSEEVENTF_VIRTUALDESK;

        Win32Native.SendInput(1, inputs, Marshal.SizeOf<Win32Native.INPUT>());
        Win32Native.SetCursorPos(x, y);
    }

    public void MouseLeftDown() => SendMouseButton(Win32Native.MOUSEEVENTF_LEFTDOWN);
    public void MouseLeftUp()   => SendMouseButton(Win32Native.MOUSEEVENTF_LEFTUP);

    private static void SendMouseButton(uint flags)
    {
        var inputs = new Win32Native.INPUT[1];
        inputs[0].type = Win32Native.INPUT_MOUSE;
        inputs[0].U.mi.dwFlags = flags;
        Win32Native.SendInput(1, inputs, Marshal.SizeOf<Win32Native.INPUT>());
    }

    public bool IsKeyDown(Keys key)
    {
        return (Win32Native.GetAsyncKeyState((int)key) & 0x8000) != 0;
    }

    public IntPtr GetForegroundWindow() => Win32Native.GetForegroundWindow();

    public void SetForegroundWindow(IntPtr hWnd) => Win32Native.SetForegroundWindow(hWnd);

    public bool ActivateWindow(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero)
            return false;

        if (Win32Native.IsIconic(hWnd))
            Win32Native.ShowWindow(hWnd, Win32Native.SW_RESTORE);

        if (Win32Native.GetForegroundWindow() == hWnd)
            return true;

        IntPtr fg = Win32Native.GetForegroundWindow();
        uint currentTid = Win32Native.GetCurrentThreadId();
        uint fgTid      = fg != IntPtr.Zero ? Win32Native.GetWindowThreadProcessId(fg, out _) : 0;
        uint targetTid  = Win32Native.GetWindowThreadProcessId(hWnd, out _);

        bool attachedFg = false;
        bool attachedTarget = false;
        try
        {
            if (fgTid != 0 && fgTid != currentTid)
                attachedFg = Win32Native.AttachThreadInput(currentTid, fgTid, true);
            if (targetTid != 0 && targetTid != currentTid && targetTid != fgTid)
                attachedTarget = Win32Native.AttachThreadInput(currentTid, targetTid, true);

            Win32Native.BringWindowToTop(hWnd);
            Win32Native.SetForegroundWindow(hWnd);
        }
        finally
        {
            if (attachedTarget)
                Win32Native.AttachThreadInput(currentTid, targetTid, false);
            if (attachedFg)
                Win32Native.AttachThreadInput(currentTid, fgTid, false);
        }

        return Win32Native.GetForegroundWindow() == hWnd;
    }

    public bool IsColoringPixelsWindow(IntPtr hWnd, IntPtr cachedGameHwnd)
    {
        if (hWnd == IntPtr.Zero)
            return false;
        if (cachedGameHwnd != IntPtr.Zero && hWnd == cachedGameHwnd)
            return true;

        uint cachedPid = _cachedGamePid;
        if (cachedPid != 0)
        {
            Win32Native.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == cachedPid)
                return true;
        }

        var sb = new StringBuilder(64);
        if (Win32Native.GetWindowText(hWnd, sb, sb.Capacity) <= 0)
            return false;

        string title = sb.ToString();
        return title.Equals("Coloring Pixels", StringComparison.OrdinalIgnoreCase) ||
               title.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase);
    }

    public IntPtr FindGameWindow()
    {
        // 1. Ricerca diretta e prioritaria sul processo esatto del gioco (mai browser/Steam/Explorer!)
        foreach (var proc in Process.GetProcessesByName("ColoringPixels"))
        {
            try
            {
                if (proc.MainWindowHandle != IntPtr.Zero)
                {
                    _cachedGamePid = (uint)proc.Id;
                    return proc.MainWindowHandle;
                }
            }
            catch { }
        }

        // 2. Fallback su titolo esatto della finestra Unity
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.MainWindowHandle == IntPtr.Zero)
                    continue;

                string title = proc.MainWindowTitle;
                if (title.Equals("Coloring Pixels", StringComparison.OrdinalIgnoreCase) ||
                    title.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase))
                {
                    _cachedGamePid = (uint)proc.Id;
                    return proc.MainWindowHandle;
                }
            }
            catch { }
        }

        _cachedGamePid = 0;
        return IntPtr.Zero;
    }

    public bool TryGetClientScreenRect(IntPtr hWnd, out Rectangle clientScreenRect)
    {
        clientScreenRect = Rectangle.Empty;
        if (hWnd == IntPtr.Zero || Win32Native.IsIconic(hWnd))
            return false;

        if (!Win32Native.GetClientRect(hWnd, out Win32Native.RECT rc))
            return false;

        int w = rc.Right - rc.Left;
        int h = rc.Bottom - rc.Top;
        if (w < 200 || h < 200)
            return false;

        var pt = new Win32Native.POINT { X = rc.Left, Y = rc.Top };
        if (!Win32Native.ClientToScreen(hWnd, ref pt))
            return false;

        clientScreenRect = new Rectangle(pt.X, pt.Y, w, h);
        return true;
    }

    public void WaitMicroseconds(long microseconds)
    {
        if (microseconds <= 0)
            return;

        long start = Stopwatch.GetTimestamp();
        long targetTicks = (microseconds * Stopwatch.Frequency) / 1_000_000L;

        if (microseconds > 2500)
        {
            int sleepMs = (int)((microseconds - 1500) / 1000);
            if (sleepMs > 0)
                Thread.Sleep(sleepMs);
        }

        while ((Stopwatch.GetTimestamp() - start) < targetTicks)
        {
            Thread.SpinWait(20);
        }
    }
}
