using System;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Core.Models;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Tray;

internal sealed class TrayIconController : IDisposable
{
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _menu;

    public TrayIconController(
        Icon? icon,
        Action onShow,
        Action onToggleVisibility,
        Action onStartStop,
        Action onExit)
    {
        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = ModTheme.Surface,
            ForeColor = ModTheme.Text,
            Renderer = new ModMenuRenderer()
        };

        var itemToggle = new ToolStripMenuItem("Mostra / Nascondi");
        itemToggle.Click += (_, _) => onToggleVisibility();

        var itemStart = new ToolStripMenuItem("Avvia / Ferma");
        itemStart.Click += (_, _) => onStartStop();

        var itemExit = new ToolStripMenuItem("Esci");
        itemExit.Click += (_, _) => onExit();

        _menu.Items.Add(itemToggle);
        _menu.Items.Add(itemStart);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(itemExit);

        _trayIcon = new NotifyIcon
        {
            Icon = icon ?? SystemIcons.Application,
            Text = AppMetadata.Title,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                onShow();
        };
        _trayIcon.DoubleClick += (_, _) => onShow();
    }

    public void Dispose()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
    }
}
