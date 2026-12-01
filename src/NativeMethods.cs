using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace PixelBot;

internal static class NativeMethods
{
    public const int WM_HOTKEY      = 0x0312;
    public const int WH_KEYBOARD_LL = 13;
    public const int WM_KEYDOWN     = 0x0100;
    public const int WM_SYSKEYDOWN  = 0x0104;

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    public const int SW_RESTORE = 9;
    public const int SW_SHOW    = 5;

    public const uint MOUSEEVENTF_MOVE        = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN    = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP      = 0x0004;
    public const uint MOUSEEVENTF_WHEEL       = 0x0800;
    public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
    public const uint MOUSEEVENTF_ABSOLUTE    = 0x8000;

    public const int SM_XVIRTUALSCREEN  = 76;
    public const int SM_YVIRTUALSCREEN  = 77;
    public const int SM_CXVIRTUALSCREEN = 78;
    public const int SM_CYVIRTUALSCREEN = 79;

    public const uint INPUT_MOUSE    = 0;
    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public int mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    public static bool IsColoringPixelsWindow(IntPtr hWnd, IntPtr cachedGameHwnd)
    {
        if (hWnd == IntPtr.Zero)
            return false;
        if (cachedGameHwnd != IntPtr.Zero && hWnd == cachedGameHwnd)
            return true;

        var sb = new StringBuilder(64);
        if (GetWindowText(hWnd, sb, sb.Capacity) <= 0)
            return false;

        string title = sb.ToString();
        return title.Contains("Coloring Pixels", StringComparison.OrdinalIgnoreCase) ||
               title.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

    public static void EnableRoundedCorners(IntPtr handle)
    {
        try
        {
            // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2
            int pref = 2;
            DwmSetWindowAttribute(handle, 33, ref pref, sizeof(int));
        }
        catch
        {
            // Ignora su versioni Windows che non supportano DWM corner preference
        }
    }

    public static void DragWindow(IntPtr handle)
    {
        ReleaseCapture();
        SendMessage(handle, 0xA1, 0x2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern uint GetPrivateProfileString(
        string lpAppName, string lpKeyName, string lpDefault,
        StringBuilder lpReturnedString, uint nSize, string lpFileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool WritePrivateProfileString(
        string lpAppName, string lpKeyName, string lpString, string lpFileName);

    /// <summary>
    /// Muove il cursore iniettando un pacchetto hardware WM_MOUSEMOVE assoluto tramite SendInput
    /// oltre a SetCursorPos. Questo garantisce che il motore Unity di Coloring Pixels riceva
    /// ogni singolo spostamento nella coda di input anche ad altissima velocità.
    /// </summary>
    public static void MoveCursorHardware(int screenX, int screenY)
    {
        SetCursorPos(screenX, screenY);

        int vLeft   = GetSystemMetrics(SM_XVIRTUALSCREEN);
        int vTop    = GetSystemMetrics(SM_YVIRTUALSCREEN);
        int vWidth  = Math.Max(1, GetSystemMetrics(SM_CXVIRTUALSCREEN) - 1);
        int vHeight = Math.Max(1, GetSystemMetrics(SM_CYVIRTUALSCREEN) - 1);

        int absX = (int)Math.Round(((double)(screenX - vLeft) * 65535.0) / vWidth);
        int absY = (int)Math.Round(((double)(screenY - vTop)  * 65535.0) / vHeight);

        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi.dx = Math.Clamp(absX, 0, 65535);
        input[0].U.mi.dy = Math.Clamp(absY, 0, 65535);
        input[0].U.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void MouseLeftDown()
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void MouseLeftUp()
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void MouseWheel(int delta)
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
        input[0].U.mi.mouseData = delta;
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void SendKeyPress(Keys key)
    {
        var inputs = new INPUT[2];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].U.ki.wVk = (ushort)key;

        inputs[1].type = INPUT_KEYBOARD;
        inputs[1].U.ki.wVk = (ushort)key;
        inputs[1].U.ki.dwFlags = KEYEVENTF_KEYUP;

        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    public static bool IsKeyDown(Keys key)
    {
        return (GetAsyncKeyState((int)key) & 0x8000) != 0;
    }

    public static IntPtr FindGameWindow()
    {
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.MainWindowHandle == IntPtr.Zero)
                    continue;

                string pName = proc.ProcessName;
                string title = proc.MainWindowTitle;
                if (pName.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase) ||
                    title.Contains("Coloring Pixels", StringComparison.OrdinalIgnoreCase) ||
                    title.Equals("ColoringPixels", StringComparison.OrdinalIgnoreCase))
                {
                    return proc.MainWindowHandle;
                }
            }
            catch
            {
                // Ignora processi di sistema non accessibili
            }
        }
        return IntPtr.Zero;
    }

    public static bool TryGetClientScreenRect(IntPtr hWnd, out Rectangle clientScreenRect)
    {
        clientScreenRect = Rectangle.Empty;
        if (hWnd == IntPtr.Zero || IsIconic(hWnd))
            return false;

        if (!GetClientRect(hWnd, out RECT rc))
            return false;

        int w = rc.Right - rc.Left;
        int h = rc.Bottom - rc.Top;
        if (w < 200 || h < 200)
            return false;

        POINT pt = new POINT { X = rc.Left, Y = rc.Top };
        if (!ClientToScreen(hWnd, ref pt))
            return false;

        clientScreenRect = new Rectangle(pt.X, pt.Y, w, h);
        return true;
    }

    /// <summary>
    /// Attesa ad altissima precisione basata su QueryPerformanceCounter (risoluzione al microsecondo).
    /// </summary>
    public static void WaitMicroseconds(long microseconds)
    {
        if (microseconds <= 0)
            return;

        long start = Stopwatch.GetTimestamp();
        long targetTicks = (microseconds * Stopwatch.Frequency) / 1_000_000L;

        if (microseconds > 2500)
        {
            int sleepMs = (int)((microseconds - 1500) / 1000);
            if (sleepMs > 0)
                System.Threading.Thread.Sleep(sleepMs);
        }

        while ((Stopwatch.GetTimestamp() - start) < targetTicks)
        {
            System.Threading.Thread.SpinWait(20);
        }
    }
}
