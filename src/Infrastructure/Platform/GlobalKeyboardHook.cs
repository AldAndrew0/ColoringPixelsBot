using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Platform;

internal enum HotkeyAction
{
    EmergencyStop,
    ToggleVisibility,
    ToggleStartStop,
    AutoCalibrate,
    ResetCalibration
}

/// <summary>
/// Hook tastiera globale WH_KEYBOARD_LL contesto-sicuro:
/// intercetta e consuma i tasti solo quando Coloring Pixels o PixelBot sono in primo piano,
/// rispettando il blocco da finestra nascosta (F1/F2 disattivati).
/// </summary>
internal sealed class GlobalKeyboardHook : IDisposable
{
    private readonly IInputService _input;
    private readonly Func<bool> _canProcess;
    private readonly Func<bool> _isWindowVisible;
    private readonly Func<bool> _isBotRunning;
    private readonly Func<IntPtr> _getBotHandle;
    private readonly Func<IntPtr> _getCachedGameHwnd;
    private readonly Action<HotkeyAction> _onHotkey;

    private IntPtr _hookId = IntPtr.Zero;
    private Win32Native.LowLevelKeyboardProc? _hookProc;
    private long _lastHotkeyTick;

    private volatile int _vkStart  = (int)Keys.Oem5;
    private volatile int _vkToggle = (int)Keys.N;
    private volatile int _vkAuto   = (int)Keys.F1;
    private volatile int _vkReset  = (int)Keys.F2;

    public GlobalKeyboardHook(
        IInputService input,
        Func<bool> canProcess,
        Func<bool> isWindowVisible,
        Func<bool> isBotRunning,
        Func<IntPtr> getBotHandle,
        Func<IntPtr> getCachedGameHwnd,
        Action<HotkeyAction> onHotkey)
    {
        _input = input;
        _canProcess = canProcess;
        _isWindowVisible = isWindowVisible;
        _isBotRunning = isBotRunning;
        _getBotHandle = getBotHandle;
        _getCachedGameHwnd = getCachedGameHwnd;
        _onHotkey = onHotkey;
    }

    public void UpdateBindings(AppSettings settings)
    {
        _vkStart  = (int)AppSettings.ParseKey(settings.HK_Start,     Keys.Oem5);
        _vkToggle = (int)AppSettings.ParseKey(settings.HK_ToggleGui, Keys.N);
        _vkAuto   = (int)AppSettings.ParseKey(settings.HK_Auto,      Keys.F1);
        _vkReset  = (int)AppSettings.ParseKey(settings.HK_Reset,     Keys.F2);
    }

    public void Install()
    {
        if (_hookId != IntPtr.Zero)
            return;

        _hookProc = HookCallback;
        using Process curProc = Process.GetCurrentProcess();
        using ProcessModule? curMod = curProc.MainModule;
        IntPtr hMod = Win32Native.GetModuleHandle(curMod?.ModuleName);
        _hookId = Win32Native.SetWindowsHookEx(Win32Native.WH_KEYBOARD_LL, _hookProc, hMod, 0);
        if (_hookId == IntPtr.Zero)
            _hookId = Win32Native.SetWindowsHookEx(Win32Native.WH_KEYBOARD_LL, _hookProc, IntPtr.Zero, 0);
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    private static bool IsTypingKey(int vk)
    {
        if (vk >= (int)Keys.A && vk <= (int)Keys.Z) return true;
        if (vk >= (int)Keys.D0 && vk <= (int)Keys.D9) return true;
        if (vk >= (int)Keys.NumPad0 && vk <= (int)Keys.NumPad9) return true;
        if (vk == (int)Keys.Space) return true;
        if ((vk >= 0xBA && vk <= 0xDF) || vk == 0xE2) return true;
        return false;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _canProcess() &&
            (wParam == (IntPtr)Win32Native.WM_KEYDOWN || wParam == (IntPtr)Win32Native.WM_SYSKEYDOWN))
        {
            if (_input.IsKeyDown(Keys.ControlKey) || _input.IsKeyDown(Keys.Menu))
                return Win32Native.CallNextHookEx(_hookId, nCode, wParam, lParam);

            int vk = Marshal.ReadInt32(lParam);
            long now = Environment.TickCount64;

            bool isEsc    = (vk == (int)Keys.Escape);
            bool isToggle = (vk == _vkToggle);
            bool isStart  = (vk == _vkStart) || (_vkStart == (int)Keys.Oem5 && vk == (int)Keys.OemBackslash);
            bool isAuto   = (vk == _vkAuto);
            bool isReset  = (vk == _vkReset);

            if (isEsc && _isBotRunning())
            {
                _onHotkey(HotkeyAction.EmergencyStop);
                return (IntPtr)1;
            }

            if (isToggle || isStart || isAuto || isReset)
            {
                IntPtr fg = _input.GetForegroundWindow();
                bool isGameOrBot = (fg == _getBotHandle()) || _input.IsColoringPixelsWindow(fg, _getCachedGameHwnd());

                if (isToggle && (isGameOrBot || !IsTypingKey(_vkToggle)))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        _onHotkey(HotkeyAction.ToggleVisibility);
                    }
                    return (IntPtr)1;
                }

                if (isStart && (_isBotRunning() || isGameOrBot))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        _onHotkey(HotkeyAction.ToggleStartStop);
                    }
                    return (IntPtr)1;
                }

                if (_isWindowVisible() && isGameOrBot && isAuto)
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        _onHotkey(HotkeyAction.AutoCalibrate);
                    }
                    return (IntPtr)1;
                }

                if (_isWindowVisible() && isGameOrBot && isReset)
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        _onHotkey(HotkeyAction.ResetCalibration);
                    }
                    return (IntPtr)1;
                }
            }
        }

        return Win32Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }
}
