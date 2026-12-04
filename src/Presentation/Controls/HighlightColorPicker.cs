using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Selettore visivo a quadratini colore per l'Evidenziatore:
/// -1 = Spento (trasparente con ×), 0 = Grigio, 1 = Ciano Elettrico,
/// 2 = Magenta Neon, 3 = Lime Acido, 4 = Viola UV, 5 = Adattivo in tempo reale.
/// </summary>
internal sealed class HighlightColorPicker : Control
{
    private readonly record struct SwatchDef(int Code, Color SwatchColor, string TipText, bool IsOff, bool IsAdaptive);

    private static readonly SwatchDef[] Swatches =
    {
        new(-1, Color.Transparent,                "Evidenziatore: Spento (×)",                                     IsOff: true,  IsAdaptive: false),
        new(0,  Color.FromArgb(164, 174, 188),    "Evidenziatore: Grigio neutro",                                  IsOff: false, IsAdaptive: false),
        new(1,  Color.FromArgb(30, 230, 250),     "Evidenziatore: Ciano Elettrico (alto contrasto)",               IsOff: false, IsAdaptive: false),
        new(2,  Color.FromArgb(255, 46, 245),     "Evidenziatore: Magenta Neon (raro nei disegni)",                IsOff: false, IsAdaptive: false),
        new(3,  Color.FromArgb(156, 255, 26),     "Evidenziatore: Lime Acido (ultra visibile)",                    IsOff: false, IsAdaptive: false),
        new(4,  Color.FromArgb(166, 77, 255),     "Evidenziatore: Viola UV (alto contrasto)",                      IsOff: false, IsAdaptive: false),
        new(5,  Color.FromArgb(164, 174, 188),    "Evidenziatore: Adattivo (base grigio, cambia colore in tempo reale se poco visibile)", IsOff: false, IsAdaptive: true)
    };

    private readonly ModToolTip? _toolTip;
    private int _selectedCode = -1;
    private int _hoverIdx = -1;

    public event Action<int>? SelectionChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedCode
    {
        get => _selectedCode;
        set
        {
            int clamped = (value < 0 || value > 5) ? -1 : value;
            if (_selectedCode != clamped)
            {
                _selectedCode = clamped;
                Invalidate();
            }
        }
    }

    public HighlightColorPicker(ModToolTip? toolTip)
    {
        _toolTip = toolTip;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        MouseMove  += OnPickerMouseMove;
        MouseLeave += (_, _) => { _hoverIdx = -1; Invalidate(); };
        MouseDown  += OnPickerMouseDown;
    }

    private Rectangle GetSwatchRect(int idx)
    {
        int count = Swatches.Length;
        const int gap = 4;
        int sw = (Width - gap * (count - 1)) / count;
        int totalW = count * sw + (count - 1) * gap;
        int startX = (Width - totalW) / 2;
        return new Rectangle(startX + idx * (sw + gap), 1, sw, Height - 2);
    }

    private int HitTest(Point pt)
    {
        for (int i = 0; i < Swatches.Length; i++)
        {
            if (GetSwatchRect(i).Contains(pt))
                return i;
        }
        return -1;
    }

    private void OnPickerMouseMove(object? sender, MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        if (idx != _hoverIdx)
        {
            _hoverIdx = idx;
            if (_toolTip != null && idx >= 0)
                _toolTip.SetToolTip(this, Swatches[idx].TipText);
            Invalidate();
        }
    }

    private void OnPickerMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        int idx = HitTest(e.Location);
        if (idx < 0)
            return;

        int code = Swatches[idx].Code;
        _selectedCode = code;
        Invalidate();
        SelectionChanged?.Invoke(code);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var bg = new SolidBrush(Parent?.BackColor ?? ModTheme.Surface);
        e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        bool is3D = ModTheme.CurrentStyle == UiVisualStyle.Voxel3D;

        for (int i = 0; i < Swatches.Length; i++)
        {
            SwatchDef sw = Swatches[i];
            Rectangle r = GetSwatchRect(i);
            bool selected = sw.Code == _selectedCode;
            bool hovered  = i == _hoverIdx;

            // Contorno esterno coerente col tema (blocco solido in 3D, pixel angoli tagliati in 2D)
            Color frameCol = selected ? ModTheme.Text : (hovered ? ModTheme.Accent : ModTheme.PixelBorder);
            using (var frame = new SolidBrush(frameCol))
            {
                if (is3D)
                {
                    g.FillRectangle(frame, r);
                }
                else
                {
                    g.FillRectangle(frame, r.X + 1, r.Y, r.Width - 2, r.Height);
                    g.FillRectangle(frame, r.X, r.Y + 1, r.Width, r.Height - 2);
                }
            }

            // Sottile bordo ink interno quando selezionato/hover per massimo stacco
            Rectangle inner;
            if (selected || hovered)
            {
                using var innerInk = new SolidBrush(ModTheme.PixelBorder);
                g.FillRectangle(innerInk, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
                inner = new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
            }
            else
            {
                inner = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            }

            int extrude = is3D ? 3 : 2;

            if (sw.IsOff)
            {
                DrawCheckerboard(g, inner);
                if (is3D)
                {
                    using var sh = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
                    g.FillRectangle(sh, inner.X, inner.Bottom - 2, inner.Width, 2);
                    g.FillRectangle(sh, inner.Right - 2, inner.Y, 2, inner.Height);
                }
                using var penX = new Pen(selected ? Color.FromArgb(248, 96, 96) : ModTheme.Text, 2f);
                g.DrawLine(penX, inner.Left + 5, inner.Top + 4, inner.Right - 5, inner.Bottom - 4);
                g.DrawLine(penX, inner.Right - 5, inner.Top + 4, inner.Left + 5, inner.Bottom - 4);
            }
            else if (sw.IsAdaptive)
            {
                // Quadranti vividi della palette adattiva (Corallo, Ciano, Lime, Magenta) + rombo contrasto B/N
                int hw = inner.Width / 2;
                int hh = inner.Height / 2;
                using (var b1 = new SolidBrush(Color.FromArgb(255, 44, 52)))  g.FillRectangle(b1, inner.X, inner.Y, hw, hh);
                using (var b2 = new SolidBrush(Color.FromArgb(0, 234, 255)))  g.FillRectangle(b2, inner.X + hw, inner.Y, inner.Width - hw, hh);
                using (var b3 = new SolidBrush(Color.FromArgb(124, 255, 16))) g.FillRectangle(b3, inner.X, inner.Y + hh, hw, inner.Height - hh);
                using (var b4 = new SolidBrush(Color.FromArgb(255, 26, 224))) g.FillRectangle(b4, inner.X + hw, inner.Y + hh, inner.Width - hw, inner.Height - hh);

                if (is3D)
                {
                    using var sh = new SolidBrush(Color.FromArgb(95, 0, 0, 0));
                    g.FillRectangle(sh, inner.X, inner.Bottom - extrude, inner.Width, extrude);
                    g.FillRectangle(sh, inner.Right - 2, inner.Y, 2, inner.Height);
                }

                int cx = inner.X + inner.Width / 2;
                int cy = inner.Y + (inner.Height - (is3D ? 2 : 0)) / 2;
                // Rombo contrasto pixel-art (esterno scuro, interno bianco + nucleo nero)
                using var dark = new SolidBrush(Color.FromArgb(16, 16, 22));
                g.FillRectangle(dark, cx - 2, cy - 5, 4, 10);
                g.FillRectangle(dark, cx - 5, cy - 2, 10, 4);
                g.FillRectangle(dark, cx - 4, cy - 4, 8, 8);
                using var light = new SolidBrush(Color.White);
                g.FillRectangle(light, cx - 1, cy - 3, 2, 6);
                g.FillRectangle(light, cx - 3, cy - 1, 6, 2);
                g.FillRectangle(light, cx - 2, cy - 2, 4, 4);
                g.FillRectangle(dark, cx - 1, cy - 1, 2, 2);
            }
            else
            {
                using var fill = new SolidBrush(sw.SwatchColor);
                g.FillRectangle(fill, inner);
                // Luce superiore + sinistra (faccia 3D illuminata)
                using var hi = new SolidBrush(Color.FromArgb(is3D ? 120 : 90, 255, 255, 255));
                g.FillRectangle(hi, inner.X, inner.Y, inner.Width, 2);
                if (is3D) g.FillRectangle(hi, inner.X, inner.Y, 2, inner.Height - extrude);
                // Ombra estrusa inferiore + destra (blocco voxel 3D)
                using var sh = new SolidBrush(Color.FromArgb(is3D ? 115 : 75, 0, 0, 0));
                g.FillRectangle(sh, inner.X, inner.Bottom - extrude, inner.Width, extrude);
                if (is3D) g.FillRectangle(sh, inner.Right - 2, inner.Y + 2, 2, inner.Height - 2);
            }
        }
    }

    private static void DrawCheckerboard(Graphics g, Rectangle rect)
    {
        const int cell = 4;
        using var c1 = new SolidBrush(Color.FromArgb(42, 42, 48));
        using var c2 = new SolidBrush(Color.FromArgb(68, 68, 78));
        for (int y = 0; y < rect.Height; y += cell)
        {
            for (int x = 0; x < rect.Width; x += cell)
            {
                bool even = ((x / cell) + (y / cell)) % 2 == 0;
                int w = Math.Min(cell, rect.Width - x);
                int h = Math.Min(cell, rect.Height - y);
                g.FillRectangle(even ? c1 : c2, rect.X + x, rect.Y + y, w, h);
            }
        }
    }
}
