using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Tab pixel-art con barra inferiore Oro Coloring Pixels.
/// </summary>
internal sealed class ModTabButton : Control
{
    private bool _active;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => _active;
        set
        {
            if (_active != value)
            {
                _active = value;
                Invalidate();
            }
        }
    }

    public ModTabButton(string text, bool active)
    {
        Text = text;
        _active = active;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Base;
        Font = new Font("Consolas", 9.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;

        using var bg = new SolidBrush(_active ? ModTheme.Surface : (_hovered ? ModTheme.SurfaceHover : ModTheme.Base));
        g.FillRectangle(bg, ClientRectangle);

        Color textCol = _active ? ModTheme.Accent : (_hovered ? ModTheme.Text : ModTheme.TextMuted);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            new Rectangle(0, 0, Width, Height - 3),
            textCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        if (_active)
        {
            using var bar = new SolidBrush(ModTheme.Accent);
            g.FillRectangle(bar, 0, Height - 3, Width, 3);
        }
    }
}
