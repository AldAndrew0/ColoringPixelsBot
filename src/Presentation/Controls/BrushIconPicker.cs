using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Selettore visivo a icone griglia per la dimensione del pennello live (1×1, 3×3, 5×5).
/// </summary>
internal sealed class BrushIconPicker : Control
{
    private static readonly string[] Tips =
    {
        "Pennello 1×1 — colorazione singola standard",
        "Pennello 3×3 — colora un'area 3×3 con zero errori",
        "Pennello 5×5 — colora un'area 5×5 con zero errori"
    };

    private readonly ModToolTip? _toolTip;
    private int _selectedRadius;
    private int _hoverIdx = -1;

    public event Action<int>? RadiusChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedRadius
    {
        get => _selectedRadius;
        set
        {
            int clamped = Math.Clamp(value, 0, 2);
            if (_selectedRadius != clamped)
            {
                _selectedRadius = clamped;
                Invalidate();
            }
        }
    }

    public BrushIconPicker(ModToolTip? toolTip)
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

    private Rectangle GetButtonRect(int idx)
    {
        const int gap = 6;
        int w = (Width - gap * 2) / 3;
        return new Rectangle(idx * (w + gap), 0, w, Height);
    }

    private int HitTest(Point pt)
    {
        for (int i = 0; i < 3; i++)
            if (GetButtonRect(i).Contains(pt)) return i;
        return -1;
    }

    private void OnPickerMouseMove(object? sender, MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        if (idx != _hoverIdx)
        {
            _hoverIdx = idx;
            if (_toolTip != null && idx >= 0)
                _toolTip.SetToolTip(this, Tips[idx]);
            Invalidate();
        }
    }

    private void OnPickerMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.Location);
        if (idx < 0) return;

        _selectedRadius = idx;
        Invalidate();
        RadiusChanged?.Invoke(idx);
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

        for (int i = 0; i < 3; i++)
        {
            Rectangle r = GetButtonRect(i);
            bool sel = i == _selectedRadius;
            bool hov = i == _hoverIdx;

            Color fill   = sel ? ModTheme.Accent : (hov ? ModTheme.SurfaceHover : ModTheme.TrackOff);
            Color light  = sel ? ModTheme.AccentLight : (hov ? ModTheme.Accent : ModTheme.BevelLight);
            Color shadow = sel ? ModTheme.AccentShadow : ModTheme.BevelShadow;
            ModTheme.DrawPixelBevelBox(g, r, fill, light, shadow, shadowDepth: is3D ? 2 : 2);

            Color dotColor = sel ? ModTheme.TextOnAccent : (hov ? ModTheme.Text : ModTheme.TextMuted);
            int gridN = i == 0 ? 1 : (i == 1 ? 3 : 5);
            DrawBrushGridIcon(g, r, gridN, dotColor, is3D, sel);
        }
    }

    private static void DrawBrushGridIcon(Graphics g, Rectangle box, int n, Color color, bool is3D, bool sel)
    {
        Rectangle face = ModTheme.GetContentFaceRect(box, shadowDepth: 2);
        int cell = n == 1 ? 7 : (n == 3 ? 3 : 2);
        int gap  = n == 5 ? 1 : 2;
        int total = n * cell + (n - 1) * gap;
        int sx = face.X + (face.Width - total) / 2;
        int sy = face.Y + (face.Height - total) / 2;

        using var br = new SolidBrush(color);
        using var hi = new SolidBrush(Color.FromArgb(sel ? 75 : 70, 255, 255, 255));
        using var sh = new SolidBrush(Color.FromArgb(80, 0, 0, 0));

        for (int gy = 0; gy < n; gy++)
        {
            for (int gx = 0; gx < n; gx++)
            {
                int px = sx + gx * (cell + gap);
                int py = sy + gy * (cell + gap);
                g.FillRectangle(br, px, py, cell, cell);
                if (is3D && cell >= 3)
                {
                    g.FillRectangle(hi, px, py, cell, 1);
                    g.FillRectangle(sh, px, py + cell - 1, cell, 1);
                }
            }
        }
    }
}
