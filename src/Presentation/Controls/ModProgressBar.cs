using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

internal sealed class ModProgressBar : Control
{
    private int _percent;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Percent
    {
        get => _percent;
        set
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (_percent != clamped)
            {
                _percent = clamped;
                Invalidate();
            }
        }
    }

    public ModProgressBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Base;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var bg = new SolidBrush(BackColor);
        g.FillRectangle(bg, ClientRectangle);

        var trackRect = new RectangleF(0, 0, Width - 1, Height - 1);
        using var trackPath = ModTheme.CreateRoundedRect(trackRect, Height / 2f);
        using var trackBrush = new SolidBrush(ModTheme.Surface);
        g.FillPath(trackBrush, trackPath);

        if (_percent > 0)
        {
            float fillW = Math.Max(Height, ((Width - 1) * _percent) / 100f);
            var fillRect = new RectangleF(0, 0, fillW, Height - 1);
            using var fillPath = ModTheme.CreateRoundedRect(fillRect, Height / 2f);
            using var fillBrush = new SolidBrush(ModTheme.Accent);
            g.FillPath(fillBrush, fillPath);
        }
    }
}
