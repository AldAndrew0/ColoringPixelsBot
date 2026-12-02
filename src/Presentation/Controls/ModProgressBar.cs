using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Barra di avanzamento incorniciata in pixel-art con riempimento Oro Coloring Pixels.
/// </summary>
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
        ModTheme.DrawPixelBevelBox(g, ClientRectangle, ModTheme.TrackOff, ModTheme.BevelShadow, ModTheme.BevelLight, shadowDepth: 1);

        if (_percent > 0 && Width > 6)
        {
            int innerW = Width - 4;
            int fillW = Math.Max(4, (innerW * _percent) / 100);

            if (ModTheme.CurrentStyle == UiVisualStyle.Voxel3D)
            {
                // Blocchi voxel segmentati in 3D
                const int blockStep = 12;
                using var fill = new SolidBrush(ModTheme.Accent);
                using var hi   = new SolidBrush(ModTheme.AccentLight);
                using var sh   = new SolidBrush(ModTheme.AccentShadow);
                for (int x = 2; x < 2 + fillW; x += blockStep)
                {
                    int w = Math.Min(blockStep - 2, 2 + fillW - x);
                    if (w < 3) break;
                    g.FillRectangle(fill, x, 2, w, Height - 4);
                    g.FillRectangle(hi, x, 2, w, 2);
                    g.FillRectangle(sh, x, Height - 4, w, 2);
                }
            }
            else
            {
                using var fill = new SolidBrush(ModTheme.Accent);
                g.FillRectangle(fill, 2, 2, fillW, Height - 4);
                using var hi = new SolidBrush(ModTheme.AccentLight);
                g.FillRectangle(hi, 2, 2, fillW, 2);
            }
        }
    }
}
