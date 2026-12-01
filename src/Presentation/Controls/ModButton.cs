using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

internal sealed class ModButton : Control
{
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsPrimary { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 7f;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? CustomFill { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? CustomHover { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? CustomText { get; set; }

    public ModButton(string text, bool primary = false)
    {
        Text = text;
        IsPrimary = primary;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = new Font("Segoe UI", primary ? 9f : 8f, FontStyle.Bold);
        Cursor = Cursors.Hand;

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; _pressed = false; Invalidate(); };
        MouseDown  += (_, e) => { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } };
        MouseUp    += (_, _) => { _pressed = false; Invalidate(); };
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var parentBrush = new SolidBrush(Parent?.BackColor ?? ModTheme.Base);
        e.Graphics.FillRectangle(parentBrush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color fillCol;
        Color txtCol;
        if (CustomFill.HasValue)
        {
            fillCol = _hovered && CustomHover.HasValue ? CustomHover.Value : CustomFill.Value;
            txtCol  = CustomText ?? ModTheme.Text;
        }
        else if (IsPrimary)
        {
            fillCol = _pressed ? ModTheme.Accent : (_hovered ? ModTheme.AccentHover : ModTheme.Accent);
            txtCol  = ModTheme.TextOnAccent;
        }
        else
        {
            fillCol = _hovered ? ModTheme.SurfaceHover : ModTheme.Base;
            txtCol  = _hovered ? ModTheme.Text : ModTheme.TextMuted;
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = ModTheme.CreateRoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(fillCol);
        g.FillPath(brush, path);

        if (!IsPrimary && !CustomFill.HasValue)
        {
            using var pen = new Pen(_hovered ? ModTheme.Accent : ModTheme.Hairline, 1f);
            g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            txtCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
