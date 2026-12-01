using System;
using System.Drawing;
using System.Windows.Forms;

namespace PixelBot.Core.Interfaces;

internal interface IInputService
{
    void MoveCursorHardware(int x, int y);
    void MouseLeftDown();
    void MouseLeftUp();
    bool IsKeyDown(Keys key);
    IntPtr GetForegroundWindow();
    void SetForegroundWindow(IntPtr hWnd);
    bool ActivateWindow(IntPtr hWnd);
    bool IsColoringPixelsWindow(IntPtr hWnd, IntPtr cachedGameHwnd);
    IntPtr FindGameWindow();
    bool TryGetClientScreenRect(IntPtr hWnd, out Rectangle clientScreenRect);
    void WaitMicroseconds(long microseconds);
}
