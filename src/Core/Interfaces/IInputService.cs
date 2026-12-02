using System;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

internal interface IInputService
{
    bool IsKeyDown(Keys key);
    IntPtr GetForegroundWindow();
    bool ActivateWindow(IntPtr hWnd);
    bool IsColoringPixelsWindow(IntPtr hWnd, IntPtr cachedGameHwnd);
    IntPtr FindGameWindow(GameTarget target);
    IntPtr FindAnyGameWindow(out GameTarget detectedGame);
    bool TryGetClientScreenRect(IntPtr hWnd, out Rectangle clientScreenRect);
}
