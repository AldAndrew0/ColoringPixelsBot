using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Riga Mod Menu stile Coloring Pixels: ampia, facile da cliccare, con switch pixel-art ON/OFF.
/// </summary>
internal sealed class ModToggleRow : Control
{
    private bool _checked;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked != value)
            {
                _checked = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowBottomDivider { get; set; }

    public ModToggleRow(string label)
    {
        Text = label;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Surface;
        ForeColor = ModTheme.Text;
        Font = new Font("Consolas", 9.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;

        using (var bg = new SolidBrush(_hovered ? ModTheme.SurfaceHover : ModTheme.Surface))
            g.FillRectangle(bg, 0, 0, Width, Height);

        // Indicatore stato a sinistra: cubo 3D in Voxel3D, gomitolo lana in WoolLoop, barra pixel in Pixel2D
        if (ModTheme.CurrentStyle == UiVisualStyle.Voxel3D)
        {
            if (_checked)
                ModTheme.DrawMiniVoxelCube(g, 7, (Height - 12) / 2, 12, ModTheme.AccentLight, ModTheme.Accent, ModTheme.AccentShadow);
            else
                ModTheme.DrawMiniVoxelCube(g, 7, (Height - 12) / 2, 12, ModTheme.BevelLight, ModTheme.SurfaceHover, ModTheme.BevelShadow);
        }
        else if (ModTheme.CurrentStyle == UiVisualStyle.WoolLoop)
        {
            if (_checked)
                ModTheme.DrawMiniYarnBall(g, 8, (Height - 13) / 2, 12, ModTheme.Accent, ModTheme.AccentLight, ModTheme.AccentShadow);
            else
                ModTheme.DrawMiniYarnBall(g, 8, (Height - 13) / 2, 12, ModTheme.SurfaceHover, ModTheme.BevelLight, ModTheme.BevelShadow);
        }
        else if (_checked)
        {
            using var bar = new SolidBrush(ModTheme.Accent);
            g.FillRectangle(bar, 2, 7, 4, Height - 14);
        }

        // Etichetta voce
        int textX = ModTheme.CurrentStyle == UiVisualStyle.Pixel2D ? 14 : 26;
        Rectangle textRect = new Rectangle(textX, 0, Width - 82 - (textX - 14), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            _checked ? ModTheme.Text : ModTheme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Interruttore ON/OFF (56×24) centrato sulla faccia esatta sia in 2D sia in 3D
        const int swW = 56;
        const int swH = 24;
        int swX = Width - swW - 6;
        int swY = (Height - swH) / 2;
        var swRect = new Rectangle(swX, swY, swW, swH);

        if (_checked)
        {
            ModTheme.DrawPixelBevelBox(g, swRect, ModTheme.Accent, ModTheme.AccentLight, ModTheme.AccentShadow, shadowDepth: 2);
            Rectangle face = ModTheme.GetContentFaceRect(swRect, shadowDepth: 2);
            if (ModTheme.CurrentStyle == UiVisualStyle.WoolLoop)
            {
                var prev = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int d = Math.Max(8, face.Height - 4);
                int kx = face.Right - d - 2;
                int ky = face.Y + (face.Height - d) / 2;
                using (var knob = new SolidBrush(ModTheme.TextOnAccent)) g.FillEllipse(knob, kx, ky, d, d);
                using (var hole = new SolidBrush(ModTheme.AccentLight)) g.FillEllipse(hole, kx + d / 2 - 1, ky + d / 2 - 1, 3, 3);
                g.SmoothingMode = prev;
            }
            else
            {
                using var knob = new SolidBrush(ModTheme.TextOnAccent);
                g.FillRectangle(knob, face.Right - 9, face.Y + 2, 7, Math.Max(6, face.Height - 4));
            }
            TextRenderer.DrawText(
                g, "ON", new Font("Consolas", 7.5f, FontStyle.Bold),
                new Rectangle(face.X, face.Y, face.Width - 11, face.Height),
                ModTheme.TextOnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else
        {
            ModTheme.DrawPixelBevelBox(g, swRect, ModTheme.TrackOff, ModTheme.BevelShadow, ModTheme.BevelLight, shadowDepth: 1);
            Rectangle face = ModTheme.GetContentFaceRect(swRect, shadowDepth: 1);
            if (ModTheme.CurrentStyle == UiVisualStyle.WoolLoop)
            {
                var prev = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int d = Math.Max(8, face.Height - 4);
                int kx = face.X + 2;
                int ky = face.Y + (face.Height - d) / 2;
                using (var knob = new SolidBrush(ModTheme.TextMuted)) g.FillEllipse(knob, kx, ky, d, d);
                using (var hole = new SolidBrush(ModTheme.TrackOff)) g.FillEllipse(hole, kx + d / 2 - 1, ky + d / 2 - 1, 3, 3);
                g.SmoothingMode = prev;
            }
            else
            {
                using var knob = new SolidBrush(ModTheme.TextMuted);
                g.FillRectangle(knob, face.X + 2, face.Y + 2, 7, Math.Max(6, face.Height - 4));
            }
            TextRenderer.DrawText(
                g, "OFF", new Font("Consolas", 7.5f, FontStyle.Bold),
                new Rectangle(face.X + 11, face.Y, face.Width - 11, face.Height),
                ModTheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        if (ShowBottomDivider)
        {
            using var divBrush = new SolidBrush(ModTheme.Hairline);
            g.FillRectangle(divBrush, 10, Height - 2, Width - 20, 1);
        }
    }
}
