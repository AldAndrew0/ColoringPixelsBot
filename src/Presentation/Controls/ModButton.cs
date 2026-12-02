using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Pulsante 3D pixel-art stile Coloring Pixels con effetto pressione meccanica.
/// </summary>
internal sealed class ModButton : Control
{
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsPrimary { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 0f;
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
        Font = new Font("Consolas", primary ? 10.5f : 8.75f, FontStyle.Bold);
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

        Color fill, light, shadow, txtCol;
        if (CustomFill.HasValue)
        {
            fill   = (_hovered && CustomHover.HasValue) ? CustomHover.Value : CustomFill.Value;
            light  = _hovered ? ModTheme.BevelLight : fill;
            shadow = _hovered ? ModTheme.BevelShadow : fill;
            txtCol = _hovered ? ModTheme.Text : (CustomText ?? ModTheme.TextMuted);
        }
        else if (IsPrimary)
        {
            fill   = _hovered ? ModTheme.AccentHover : ModTheme.Accent;
            light  = _pressed ? ModTheme.AccentShadow : ModTheme.AccentLight;
            shadow = ModTheme.AccentShadow;
            txtCol = ModTheme.TextOnAccent;
        }
        else
        {
            fill   = _hovered ? ModTheme.SurfaceHover : ModTheme.Surface;
            light  = _pressed ? ModTheme.BevelShadow : (_hovered ? ModTheme.Accent : ModTheme.BevelLight);
            shadow = ModTheme.BevelShadow;
            txtCol = _hovered ? ModTheme.Text : ModTheme.Text;
        }

        int depth = _pressed ? 1 : (IsPrimary ? 4 : 3);
        var boxRect = new Rectangle(0, _pressed ? 1 : 0, Width, Height - (_pressed ? 1 : 0));
        ModTheme.DrawPixelBevelBox(g, boxRect, fill, light, shadow, shadowDepth: depth);

        var textRect = new Rectangle(2, _pressed ? 2 : 0, Width - 4, Height - depth);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            txtCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
