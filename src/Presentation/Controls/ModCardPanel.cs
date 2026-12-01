using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

internal sealed class ModCardPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 8f;

    public ModCardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Surface;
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

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = ModTheme.CreateRoundedRect(rect, CornerRadius);
        using var fill = new SolidBrush(BackColor);
        using var pen  = new Pen(ModTheme.Hairline, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}
