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
            else if (ModTheme.CurrentStyle == UiVisualStyle.WoolLoop)
            {
                // Filo di lana intrecciato con piolino lucido in punta
                var prev = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var cordRect = new RectangleF(2.5f, 2f, Math.Max(5f, fillW - 1f), Height - 4.5f);
                using (var path = ModTheme.CreateRoundedRectPath(cordRect, 3f))
                using (var fill = new SolidBrush(ModTheme.Accent))
                    g.FillPath(fill, path);

                using (var twistPen = new Pen(ModTheme.AccentShadow, 1.4f))
                using (var hiPen = new Pen(ModTheme.AccentLight, 1.0f))
                {
                    for (float x = cordRect.X + 4; x < cordRect.Right - 3; x += 8f)
                    {
                        g.DrawLine(twistPen, x, cordRect.Y + 0.5f, x - 3f, cordRect.Bottom - 0.5f);
                        g.DrawLine(hiPen, x + 2.5f, cordRect.Y + 0.5f, x - 0.5f, cordRect.Bottom - 0.5f);
                    }
                }

                // Piolino metallico in punta al filo
                float tipX = Math.Max(cordRect.X, cordRect.Right - 4.5f);
                using (var pinBr = new SolidBrush(ModTheme.Text))
                    g.FillEllipse(pinBr, tipX, cordRect.Y + 0.5f, 4f, Math.Max(4f, cordRect.Height - 1f));
                g.SmoothingMode = prev;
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
