using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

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
        Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
        Cursor = Cursors.Hand;

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new SolidBrush(_hovered ? ModTheme.SurfaceHover : BackColor))
        {
            g.FillRectangle(bg, 0, 0, Width, Height);
        }

        if (_checked)
        {
            using var bar = new SolidBrush(ModTheme.Accent);
            g.FillRectangle(bar, 0, 8, 2.5f, Height - 16);
        }

        Rectangle textRect = new Rectangle(12, 0, Width - 62, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            _checked ? ModTheme.Text : ModTheme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        const int swW = 34;
        const int swH = 18;
        int swX = Width - swW - 12;
        int swY = (Height - swH) / 2;

        var trackRect = new RectangleF(swX, swY, swW, swH);
        using var trackPath = ModTheme.CreateRoundedRect(trackRect, swH / 2f);
        using var trackBrush = new SolidBrush(_checked ? ModTheme.Accent : ModTheme.TrackOff);
        g.FillPath(trackBrush, trackPath);

        if (!_checked)
        {
            using var trackBorder = new Pen(ModTheme.Hairline, 1f);
            g.DrawPath(trackBorder, trackPath);
        }

        const int knobSize = 12;
        int knobX = _checked ? (swX + swW - knobSize - 3) : (swX + 3);
        int knobY = swY + (swH - knobSize) / 2;
        using var knobBrush = new SolidBrush(_checked ? ModTheme.TextOnAccent : ModTheme.TextMuted);
        g.FillEllipse(knobBrush, knobX, knobY, knobSize, knobSize);

        if (ShowBottomDivider)
        {
            using var divPen = new Pen(ModTheme.Hairline, 1f);
            g.DrawLine(divPen, 10, Height - 1, Width - 10, Height - 1);
        }
    }
}
