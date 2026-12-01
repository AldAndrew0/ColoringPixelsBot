using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PixelBot.Presentation.Theme;

/// <summary>
/// Palette basilare a 3 colori (Grafite Medio-Scuro, Argento Neutro, Ciano Soft)
/// per uno stile Mod Menu coerente, pulito e leggibile.
/// </summary>
internal static class ModTheme
{
    // 1. Grafite Medio-Scuro
    public static readonly Color Base         = Color.FromArgb(38, 42, 51);    // #262A33
    public static readonly Color Surface      = Color.FromArgb(47, 52, 63);    // #2F343F
    public static readonly Color SurfaceHover = Color.FromArgb(56, 62, 75);    // #383E4B
    public static readonly Color TrackOff     = Color.FromArgb(34, 38, 46);    // #22262E

    // 2. Argento Neutro (Testo e Linee Sottili)
    public static readonly Color Text         = Color.FromArgb(236, 239, 244); // #ECEFF4
    public static readonly Color TextMuted    = Color.FromArgb(158, 166, 180); // #9EA6B4
    public static readonly Color Hairline     = Color.FromArgb(66, 73, 88);    // #424958

    // 3. Accento Unico Ciano Soft
    public static readonly Color Accent       = Color.FromArgb(86, 182, 194);  // #56B6C2
    public static readonly Color AccentHover  = Color.FromArgb(106, 197, 208); // #6AC5D0
    public static readonly Color TextOnAccent = Color.FromArgb(24, 28, 34);    // #181C22

    public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class ModMenuRenderer : ToolStripProfessionalRenderer
{
    public ModMenuRenderer() : base(new ModColorTable()) { }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Selected ? ModTheme.TextOnAccent : ModTheme.Text;
        base.OnRenderItemText(e);
    }
}

internal sealed class ModColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => ModTheme.Surface;
    public override Color MenuBorder => ModTheme.Hairline;
    public override Color MenuItemBorder => ModTheme.Accent;
    public override Color MenuItemSelected => ModTheme.Accent;
    public override Color MenuItemSelectedGradientBegin => ModTheme.Accent;
    public override Color MenuItemSelectedGradientEnd => ModTheme.Accent;
    public override Color ImageMarginGradientBegin => ModTheme.Surface;
    public override Color ImageMarginGradientMiddle => ModTheme.Surface;
    public override Color ImageMarginGradientEnd => ModTheme.Surface;
}
