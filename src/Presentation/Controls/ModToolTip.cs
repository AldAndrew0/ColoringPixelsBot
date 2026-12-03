using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Tooltip custom in tema ModTheme (scuro e coerente con il gioco attivo).
/// </summary>
internal sealed class ModToolTip : ToolTip
{
    private static readonly Font TipFont = new("Consolas", 8.25f, FontStyle.Regular);

    public ModToolTip()
    {
        OwnerDraw    = true;
        InitialDelay = 200;
        ReshowDelay  = 60;
        AutoPopDelay = 6500;
        ShowAlways   = true;

        Popup += OnPopup;
        Draw  += OnDraw;
    }

    private void OnPopup(object? sender, PopupEventArgs e)
    {
        string? text = GetToolTip(e.AssociatedControl);
        if (string.IsNullOrEmpty(text))
            return;

        Size sz = TextRenderer.MeasureText(text, TipFont, new Size(250, 0), TextFormatFlags.WordBreak);
        e.ToolTipSize = new Size(sz.Width + 14, sz.Height + 10);
    }

    private void OnDraw(object? sender, DrawToolTipEventArgs e)
    {
        Graphics g = e.Graphics;
        using (var bg = new SolidBrush(ModTheme.TrackOff))
            g.FillRectangle(bg, e.Bounds);

        using (var border = new Pen(ModTheme.Accent, 1f))
            g.DrawRectangle(border, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);

        var textRect = new Rectangle(e.Bounds.X + 7, e.Bounds.Y + 5, e.Bounds.Width - 14, e.Bounds.Height - 10);
        TextRenderer.DrawText(
            g,
            e.ToolTipText,
            TipFont,
            textRect,
            ModTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
    }
}

/// <summary>
/// Piccola icona discreta (i) che mostra il tooltip descrittivo al passaggio del cursore.
/// </summary>
internal sealed class InfoBadge : Control
{
    private bool _hovered;
    private static readonly Font BadgeFont = new("Consolas", 7.25f, FontStyle.Bold);

    public InfoBadge()
    {
        Size = new Size(16, 16);
        Cursor = Cursors.Help;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var bg = new SolidBrush(Parent?.BackColor ?? ModTheme.Surface);
        e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        bool is3D   = ModTheme.CurrentStyle == UiVisualStyle.Voxel3D;
        bool isWool = ModTheme.CurrentStyle == UiVisualStyle.WoolLoop;

        Color fillCol   = _hovered ? ModTheme.Accent : ModTheme.TrackOff;
        Color lightCol  = _hovered ? ModTheme.AccentLight : ModTheme.BevelLight;
        Color shadowCol = _hovered ? ModTheme.AccentShadow : ModTheme.BevelShadow;
        Color txtCol    = _hovered ? ModTheme.TextOnAccent : ModTheme.TextMuted;

        if (isWool)
        {
            var prev = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(fillCol))
                g.FillEllipse(fill, 1, 1, Width - 3, Height - 3);
            using (var rim = new Pen(_hovered ? ModTheme.AccentLight : ModTheme.Hairline, 1.3f))
                g.DrawEllipse(rim, 1, 1, Width - 3, Height - 3);
            g.SmoothingMode = prev;

            TextRenderer.DrawText(
                g, "i", BadgeFont,
                new Rectangle(0, 0, Width, Height - 1),
                txtCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // Mini blocco smussato coerente col tema (tondo-pixel in 2D, mini-cubo in 3D)
        using (var ink = new SolidBrush(ModTheme.PixelBorder))
        {
            if (is3D)
                g.FillRectangle(ink, 0, 0, Width, Height);
            else
            {
                g.FillRectangle(ink, 2, 0, Width - 4, Height);
                g.FillRectangle(ink, 0, 2, Width, Height - 4);
                g.FillRectangle(ink, 1, 1, Width - 2, Height - 2);
            }
        }

        using (var fill = new SolidBrush(fillCol))
            g.FillRectangle(fill, 2, 2, Width - 4, Height - 4);
        using (var hi = new SolidBrush(lightCol))
            g.FillRectangle(hi, 2, 2, Width - 4, 1);
        using (var sh = new SolidBrush(shadowCol))
            g.FillRectangle(sh, 2, Height - 3, Width - 4, is3D ? 2 : 1);

        TextRenderer.DrawText(
            g, "i", BadgeFont,
            new Rectangle(0, is3D ? -1 : 0, Width, Height - 1),
            txtCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
