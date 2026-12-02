using System;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Platform;

internal sealed class Win32InputService : IInputService
{
    private volatile uint _cachedGamePid;

    public bool IsKeyDown(Keys key) => (Win32Native.GetAsyncKeyState((int)key) & 0x8000) != 0;

    public IntPtr GetForegroundWindow() => Win32Native.GetForegroundWindow();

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
               title.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase) ||
               title.Equals("Coloring Voxels", StringComparison.OrdinalIgnoreCase) ||
               title.Equals("ColoringVoxels", StringComparison.OrdinalIgnoreCase) ||
               title.Equals("WooLoop", StringComparison.OrdinalIgnoreCase);
    }

    public IntPtr FindGameWindow(GameTarget target)
    {
        string procName  = target.ProcessName();
        string titleSp   = target.DisplayName();

        foreach (var proc in Process.GetProcessesByName(procName))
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

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.MainWindowHandle == IntPtr.Zero)
                    continue;

                string title = proc.MainWindowTitle;
                if (title.Equals(titleSp, StringComparison.OrdinalIgnoreCase) ||
                    title.Equals(procName, StringComparison.OrdinalIgnoreCase))
                {
                    _cachedGamePid = (uint)proc.Id;
                    return proc.MainWindowHandle;
                }
            }
            catch { }
        }

        return IntPtr.Zero;
    }

    public IntPtr FindAnyGameWindow(out GameTarget detectedGame)
    {
        IntPtr wool = FindGameWindow(GameTarget.WooLoop);
        if (wool != IntPtr.Zero)
        {
            detectedGame = GameTarget.WooLoop;
            return wool;
        }

        IntPtr voxels = FindGameWindow(GameTarget.ColoringVoxels);
        if (voxels != IntPtr.Zero)
        {
            detectedGame = GameTarget.ColoringVoxels;
            return voxels;
        }

        IntPtr pixels = FindGameWindow(GameTarget.ColoringPixels);
        if (pixels != IntPtr.Zero)
        {
            detectedGame = GameTarget.ColoringPixels;
            return pixels;
        }

        _cachedGamePid = 0;
        detectedGame = GameTarget.ColoringPixels;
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
}
