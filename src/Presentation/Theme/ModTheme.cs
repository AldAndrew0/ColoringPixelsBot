using System;
using System.Drawing;
using System.Windows.Forms;

namespace PixelBot.Presentation.Theme;

/// <summary>
/// Tema Pixel-Art ispirato direttamente allo stile di Coloring Pixels (Dark Craft / Book Gold):
/// 1. Ardesia Canvas Scura (#201E26 / #2E2B37 / #3D394A)
/// 2. Pergamena & Contorno Pixel (#F4EFE6 / #B0A9BA / #100E14)
/// 3. Oro Libro Coloring Pixels (#D8B266 / #EAC67A / #9C7A3A)
/// </summary>
internal static class ModTheme
{
    // 1. Canvas Scura (non troppo scura, calda e leggibile)
    public static readonly Color Base         = Color.FromArgb(32, 30, 38);    // #201E26
    public static readonly Color Surface      = Color.FromArgb(46, 43, 55);    // #2E2B37
    public static readonly Color SurfaceHover = Color.FromArgb(62, 58, 74);    // #3E3A4A
    public static readonly Color TrackOff     = Color.FromArgb(24, 22, 30);    // #18161E

    // 2. Pergamena, Testo & Bordi Pixel 3D
    public static readonly Color Text         = Color.FromArgb(244, 239, 230); // #F4EFE6
    public static readonly Color TextMuted    = Color.FromArgb(176, 169, 186); // #B0A9BA
    public static readonly Color PixelBorder  = Color.FromArgb(16, 14, 20);    // #100E14
    public static readonly Color Hairline     = Color.FromArgb(68, 63, 82);    // #443F52
    public static readonly Color BevelLight   = Color.FromArgb(78, 73, 94);    // #4E495E
    public static readonly Color BevelShadow  = Color.FromArgb(22, 20, 28);    // #16141C

    // 3. Accento Unico Oro Libro Coloring Pixels
    public static readonly Color Accent       = Color.FromArgb(216, 178, 102); // #D8B266
    public static readonly Color AccentHover  = Color.FromArgb(234, 198, 122); // #EAC67A
    public static readonly Color AccentLight  = Color.FromArgb(248, 222, 158); // #F8DE9E
    public static readonly Color AccentShadow = Color.FromArgb(148, 114, 52);  // #947234
    public static readonly Color TextOnAccent = Color.FromArgb(22, 20, 26);    // #16141A

    /// <summary>
    /// Disegna un pannello/pulsante pixel-art 3D con contorno scuro da 2px, smusso luce superiore e ombra inferiore
    /// identico alle card e ai pulsanti di Coloring Pixels.
    /// </summary>
    public static void DrawPixelBevelBox(
        Graphics g,
        Rectangle rect,
        Color fill,
        Color topLight,
        Color bottomShadow,
        int shadowDepth = 2)
    {
        if (rect.Width < 6 || rect.Height < 6)
            return;

        // Sfondo pieno interno
        using (var fillBrush = new SolidBrush(fill))
            g.FillRectangle(fillBrush, rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);

        // Smusso luce (alto + sinistra)
        using (var lightBrush = new SolidBrush(topLight))
        {
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, rect.Width - 4, 2);
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, 2, rect.Height - 4);
        }

        // Smusso ombra 3D (basso + destra)
        if (shadowDepth > 0)
        {
            using var shadowBrush = new SolidBrush(bottomShadow);
            g.FillRectangle(shadowBrush, rect.X + 2, rect.Bottom - 2 - shadowDepth, rect.Width - 4, shadowDepth);
            g.FillRectangle(shadowBrush, rect.Right - 4, rect.Y + 4, 2, rect.Height - 6);
        }

        // Contorno Pixel Ink 2px (angoli tagliati di 2px in vero stile pixel-art!)
        using var ink = new SolidBrush(PixelBorder);
        g.FillRectangle(ink, rect.X + 2, rect.Y, rect.Width - 4, 2);                 // Top
        g.FillRectangle(ink, rect.X + 2, rect.Bottom - 2, rect.Width - 4, 2);        // Bottom
        g.FillRectangle(ink, rect.X, rect.Y + 2, 2, rect.Height - 4);                // Left
        g.FillRectangle(ink, rect.Right - 2, rect.Y + 2, 2, rect.Height - 4);        // Right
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
    public override Color MenuBorder => ModTheme.PixelBorder;
    public override Color MenuItemBorder => ModTheme.Accent;
    public override Color MenuItemSelected => ModTheme.Accent;
    public override Color MenuItemSelectedGradientBegin => ModTheme.Accent;
    public override Color MenuItemSelectedGradientEnd => ModTheme.Accent;
    public override Color ImageMarginGradientBegin => ModTheme.Surface;
    public override Color ImageMarginGradientMiddle => ModTheme.Surface;
    public override Color ImageMarginGradientEnd => ModTheme.Surface;
}
