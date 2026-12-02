using System;
using System.Drawing;
using System.Windows.Forms;

namespace PixelBot.Core.Interfaces;

internal interface IInputService
{
    bool IsKeyDown(Keys key);
    IntPtr GetForegroundWindow();
    bool ActivateWindow(IntPtr hWnd);
    bool IsColoringPixelsWindow(IntPtr hWnd, IntPtr cachedGameHwnd);
    IntPtr FindGameWindow();
    bool TryGetClientScreenRect(IntPtr hWnd, out Rectangle clientScreenRect);
}
