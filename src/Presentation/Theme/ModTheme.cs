using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Core.Models;

namespace PixelBot.Presentation.Theme;

internal enum UiVisualStyle
{
    Pixel2D  = 0,
    Voxel3D  = 1,
    WoolLoop = 2
}

/// <summary>
/// Sistema di temi dinamici per gioco:
/// - Coloring Pixels: Dark Craft Ardesia + Oro Libro (#201E26 / #F4EFE6 / #D8B266), smussi pixel-art 2D.
/// - Coloring Voxels: Pietra Grafite + Smeraldo Voxel (#1B1F22 / #F0F5F2 / #5EC982), blocchi 3D estrusi.
/// - WooLoop: Warm Wool Loom Noce + Filo Corallo (#231C1A / #F7EFE8 / #E47B65), telaio morbido con pioli e lana.
/// </summary>
internal static class ModTheme
{
    public static UiVisualStyle CurrentStyle { get; private set; } = UiVisualStyle.Pixel2D;

    // 1. Canvas & Superfici
    public static Color Base         { get; private set; } = Color.FromArgb(32, 30, 38);
    public static Color Surface      { get; private set; } = Color.FromArgb(46, 43, 55);
    public static Color SurfaceHover { get; private set; } = Color.FromArgb(62, 58, 74);
    public static Color TrackOff     { get; private set; } = Color.FromArgb(24, 22, 30);

    // 2. Testo & Bordi
    public static Color Text         { get; private set; } = Color.FromArgb(244, 239, 230);
    public static Color TextMuted    { get; private set; } = Color.FromArgb(176, 169, 186);
    public static Color PixelBorder  { get; private set; } = Color.FromArgb(16, 14, 20);
    public static Color Hairline     { get; private set; } = Color.FromArgb(68, 63, 82);
    public static Color BevelLight   { get; private set; } = Color.FromArgb(78, 73, 94);
    public static Color BevelShadow  { get; private set; } = Color.FromArgb(22, 20, 28);

    // 3. Accento Principale del Gioco
    public static Color Accent       { get; private set; } = Color.FromArgb(216, 178, 102);
    public static Color AccentHover  { get; private set; } = Color.FromArgb(234, 198, 122);
    public static Color AccentLight  { get; private set; } = Color.FromArgb(248, 222, 158);
    public static Color AccentShadow { get; private set; } = Color.FromArgb(148, 114, 52);
    public static Color TextOnAccent { get; private set; } = Color.FromArgb(22, 20, 26);

    public static void ApplyGameTheme(GameTarget target)
    {
        if (target == GameTarget.ColoringVoxels)
        {
            CurrentStyle = UiVisualStyle.Voxel3D;

            // Palette Dark Voxel Craft: Pietra Grafite Neutra + Smeraldo Voxel (3 colori, zero ciano acceso)
            Base         = Color.FromArgb(27, 31, 34);    // #1B1F22
            Surface      = Color.FromArgb(38, 44, 48);    // #262C30
            SurfaceHover = Color.FromArgb(51, 60, 66);    // #333C42
            TrackOff     = Color.FromArgb(18, 21, 24);    // #121518

            Text         = Color.FromArgb(240, 245, 242); // #F0F5F2
            TextMuted    = Color.FromArgb(154, 169, 160); // #9AA9A0
            PixelBorder  = Color.FromArgb(11, 13, 15);    // #0B0D0F
            Hairline     = Color.FromArgb(58, 68, 74);    // #3A444A
            BevelLight   = Color.FromArgb(74, 86, 94);    // #4A565E
            BevelShadow  = Color.FromArgb(15, 18, 20);    // #0F1214

            Accent       = Color.FromArgb(94, 201, 130);  // #5EC982 Voxel Emerald
            AccentHover  = Color.FromArgb(124, 224, 157); // #7CE09D
            AccentLight  = Color.FromArgb(180, 244, 200); // #B4F4C8
            AccentShadow = Color.FromArgb(50, 130, 78);   // #32824E
            TextOnAccent = Color.FromArgb(14, 26, 19);    // #0E1A13
            return;
        }

        if (target == GameTarget.WooLoop)
        {
            CurrentStyle = UiVisualStyle.WoolLoop;

            // Palette Warm Wool Loom: Legno Noce Scuro + Lana Corallo Caldo (3 colori riposanti e tattili)
            Base         = Color.FromArgb(35, 28, 26);    // #231C1A
            Surface      = Color.FromArgb(51, 40, 37);    // #332825
            SurfaceHover = Color.FromArgb(70, 56, 52);    // #463834
            TrackOff     = Color.FromArgb(26, 20, 18);    // #1A1412

            Text         = Color.FromArgb(247, 239, 232); // #F7EFE8
            TextMuted    = Color.FromArgb(194, 176, 166); // #C2B0A6
            PixelBorder  = Color.FromArgb(18, 13, 12);    // #120D0C
            Hairline     = Color.FromArgb(86, 69, 64);    // #564540
            BevelLight   = Color.FromArgb(99, 79, 73);    // #634F49
            BevelShadow  = Color.FromArgb(24, 18, 16);    // #181210

            Accent       = Color.FromArgb(228, 123, 101); // #E47B65 Coral Yarn
            AccentHover  = Color.FromArgb(242, 149, 128); // #F29580
            AccentLight  = Color.FromArgb(252, 189, 176); // #FCBDB0
            AccentShadow = Color.FromArgb(155, 74, 58);   // #9B4A3A
            TextOnAccent = Color.FromArgb(33, 19, 16);    // #211310
            return;
        }

        // Default: Coloring Pixels (2D) — Dark Craft + Oro Libro
        CurrentStyle = UiVisualStyle.Pixel2D;

        Base         = Color.FromArgb(32, 30, 38);    // #201E26
        Surface      = Color.FromArgb(46, 43, 55);    // #2E2B37
        SurfaceHover = Color.FromArgb(62, 58, 74);    // #3E3A4A
        TrackOff     = Color.FromArgb(24, 22, 30);    // #18161E

        Text         = Color.FromArgb(244, 239, 230); // #F4EFE6
        TextMuted    = Color.FromArgb(176, 169, 186); // #B0A9BA
        PixelBorder  = Color.FromArgb(16, 14, 20);    // #100E14
        Hairline     = Color.FromArgb(68, 63, 82);    // #443F52
        BevelLight   = Color.FromArgb(78, 73, 94);    // #4E495E
        BevelShadow  = Color.FromArgb(22, 20, 28);    // #16141C

        Accent       = Color.FromArgb(216, 178, 102); // #D8B266
        AccentHover  = Color.FromArgb(234, 198, 122); // #EAC67A
        AccentLight  = Color.FromArgb(248, 222, 158); // #F8DE9E
        AccentShadow = Color.FromArgb(148, 114, 52);  // #947234
        TextOnAccent = Color.FromArgb(22, 20, 26);    // #16141A
    }

    /// <summary>
    /// Disegna un contenitore/pulsante coerente con lo stile del gioco selezionato:
    /// - Pixel2D: smusso pixel-art piatto con angoli tagliati 2px (stile Coloring Pixels).
    /// - Voxel3D: blocco cubo 3D estruso con spessore inferiore/destro a scalino e luce isometrica (stile Coloring Voxels).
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

        if (CurrentStyle == UiVisualStyle.Voxel3D)
        {
            DrawVoxelBlockBox(g, rect, fill, topLight, bottomShadow, shadowDepth);
            return;
        }

        if (CurrentStyle == UiVisualStyle.WoolLoop)
        {
            DrawWoolCraftBox(g, rect, fill, topLight, bottomShadow, shadowDepth);
            return;
        }

        // Stile Coloring Pixels (2D): pixel-art con angoli tagliati
        using (var fillBrush = new SolidBrush(fill))
            g.FillRectangle(fillBrush, rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);

        using (var lightBrush = new SolidBrush(topLight))
        {
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, rect.Width - 4, 2);
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, 2, rect.Height - 4);
        }

        if (shadowDepth > 0)
        {
            using var shadowBrush = new SolidBrush(bottomShadow);
            g.FillRectangle(shadowBrush, rect.X + 2, rect.Bottom - 2 - shadowDepth, rect.Width - 4, shadowDepth);
            g.FillRectangle(shadowBrush, rect.Right - 4, rect.Y + 4, 2, rect.Height - 6);
        }

        using var ink = new SolidBrush(PixelBorder);
        g.FillRectangle(ink, rect.X + 2, rect.Y, rect.Width - 4, 2);
        g.FillRectangle(ink, rect.X + 2, rect.Bottom - 2, rect.Width - 4, 2);
        g.FillRectangle(ink, rect.X, rect.Y + 2, 2, rect.Height - 4);
        g.FillRectangle(ink, rect.Right - 2, rect.Y + 2, 2, rect.Height - 4);
    }

    /// <summary>
    /// Restituisce il rettangolo esatto della faccia piana visibile interna a un box DrawPixelBevelBox,
    /// garantendo centratura pixel-perfect di icone, griglie e testo sia in 2D sia sui blocchi estrusi 3D.
    /// </summary>
    public static Rectangle GetContentFaceRect(Rectangle rect, int shadowDepth = 2)
    {
        if (CurrentStyle == UiVisualStyle.Voxel3D)
        {
            int extrude = Math.Max(2, shadowDepth + 1);
            int sideW   = Math.Min(4, Math.Max(2, extrude - 1));
            int left    = rect.X + 4;
            int top     = rect.Y + 4;
            int right   = rect.Right - 2 - sideW;
            int bottom  = rect.Bottom - 2 - extrude;
            return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }

        if (CurrentStyle == UiVisualStyle.WoolLoop)
        {
            int lw = rect.X + 3;
            int tw = rect.Y + 3;
            int rw = rect.Right - 3;
            int bw = rect.Bottom - 2 - Math.Max(1, shadowDepth);
            return new Rectangle(lw, tw, Math.Max(1, rw - lw), Math.Max(1, bw - tw));
        }

        int l2 = rect.X + 4;
        int t2 = rect.Y + 4;
        int r2 = rect.Right - 4;
        int b2 = rect.Bottom - 2 - Math.Max(1, shadowDepth);
        return new Rectangle(l2, t2, Math.Max(1, r2 - l2), Math.Max(1, b2 - t2));
    }

    private static void DrawVoxelBlockBox(
        Graphics g,
        Rectangle rect,
        Color fill,
        Color topLight,
        Color bottomShadow,
        int shadowDepth)
    {
        int extrude = Math.Max(2, shadowDepth + 1);
        int sideW   = Math.Min(4, Math.Max(2, extrude - 1));

        // Faccia frontale piena del blocco voxel
        using (var fillBrush = new SolidBrush(fill))
            g.FillRectangle(fillBrush, rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);

        // Bordo superiore + sinistro illuminati (faccia superiore del cubo 3D)
        using (var lightBrush = new SolidBrush(topLight))
        {
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, rect.Width - 4 - sideW, 3);
            g.FillRectangle(lightBrush, rect.X + 2, rect.Y + 2, 3, rect.Height - 4 - extrude);
        }

        // Estrusione 3D inferiore + parete laterale destra
        using (var shadowBrush = new SolidBrush(bottomShadow))
        {
            g.FillRectangle(shadowBrush, rect.X + 2, rect.Bottom - 2 - extrude, rect.Width - 4, extrude);
            g.FillRectangle(shadowBrush, rect.Right - 2 - sideW, rect.Y + 3, sideW, rect.Height - 5);
        }

        // Contorno ink pieno ad angoli netti 3D (cubo solido)
        using var ink = new SolidBrush(PixelBorder);
        g.FillRectangle(ink, rect.X, rect.Y, rect.Width, 2);
        g.FillRectangle(ink, rect.X, rect.Bottom - 2, rect.Width, 2);
        g.FillRectangle(ink, rect.X, rect.Y, 2, rect.Height);
        g.FillRectangle(ink, rect.Right - 2, rect.Y, 2, rect.Height);

        // Linea di piega 3D sottile sopra il gradino estruso (effetto voxel sovrapposto)
        if (rect.Height >= 26)
        {
            using var crease = new SolidBrush(Color.FromArgb(70, PixelBorder));
            g.FillRectangle(crease, rect.X + 2, rect.Bottom - 2 - extrude, rect.Width - 4, 1);
        }
    }

    public static GraphicsPath CreateRoundedRectPath(RectangleF bounds, float radius)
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

    /// <summary>
    /// Contenitore morbido stile telaio WooLoop: angoli arrotondati tattili, bordo caldo, spessore morbido e riflesso superiore.
    /// </summary>
    private static void DrawWoolCraftBox(
        Graphics g,
        Rectangle rect,
        Color fill,
        Color topLight,
        Color bottomShadow,
        int shadowDepth)
    {
        var prevSmooth = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            float rad = rect.Height <= 24 ? 5f : (rect.Height <= 34 ? 6f : 8f);
            var outer = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1.5f, rect.Height - 1.5f);

            // Ombra/base inferiore morbida
            using (var basePath = CreateRoundedRectPath(outer, rad))
            using (var shBrush = new SolidBrush(bottomShadow))
                g.FillPath(shBrush, basePath);

            // Corpo superiore rialzato di shadowDepth
            float lift = Math.Min(Math.Max(1f, shadowDepth), Math.Max(1f, outer.Height - 6f));
            var faceRect = new RectangleF(outer.X + 0.5f, outer.Y + 0.5f, outer.Width - 1f, outer.Height - lift);
            using (var facePath = CreateRoundedRectPath(faceRect, Math.Max(2f, rad - 0.5f)))
            using (var fillBrush = new SolidBrush(fill))
                g.FillPath(fillBrush, facePath);

            // Riflesso superiore morbido
            if (faceRect.Width > 12)
            {
                using var hiPen = new Pen(Color.FromArgb(145, topLight), 1.3f);
                g.DrawLine(hiPen, faceRect.X + rad * 0.7f, faceRect.Y + 1.2f, faceRect.Right - rad * 0.7f, faceRect.Y + 1.2f);
            }

            // Contorno telaio scuro morbido
            using (var borderPath = CreateRoundedRectPath(outer, rad))
            using (var pen = new Pen(PixelBorder, 1.5f))
                g.DrawPath(pen, borderPath);
        }
        finally
        {
            g.SmoothingMode = prevSmooth;
        }
    }

    /// <summary>
    /// Disegna 4 micro-pioli metallici negli angoli di una card nello stile WooLoop.
    /// </summary>
    public static void DrawWoolCornerPins(Graphics g, Rectangle rect)
    {
        if (rect.Width < 36 || rect.Height < 28)
            return;

        var prevSmooth = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            const int inset = 5;
            Point[] pts =
            {
                new(rect.X + inset, rect.Y + inset),
                new(rect.Right - inset - 4, rect.Y + inset),
                new(rect.X + inset, rect.Bottom - inset - 5),
                new(rect.Right - inset - 4, rect.Bottom - inset - 5)
            };

            using var rim = new SolidBrush(PixelBorder);
            using var pin = new SolidBrush(Color.FromArgb(164, 152, 146));
            using var spec = new SolidBrush(Color.FromArgb(236, 228, 222));
            foreach (Point p in pts)
            {
                g.FillEllipse(rim, p.X, p.Y, 4.5f, 4.5f);
                g.FillEllipse(pin, p.X + 0.5f, p.Y + 0.5f, 3.3f, 3.3f);
                g.FillEllipse(spec, p.X + 1.0f, p.Y + 0.9f, 1.3f, 1.3f);
            }
        }
        finally
        {
            g.SmoothingMode = prevSmooth;
        }
    }

    /// <summary>
    /// Disegna un mini gomitolo di lana con fili incrociati (usato nello stile WooLoop).
    /// </summary>
    public static void DrawMiniYarnBall(Graphics g, int x, int y, int size, Color mainCol, Color lightCol, Color shadowCol)
    {
        var prevSmooth = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using (var sh = new SolidBrush(shadowCol))
                g.FillEllipse(sh, x, y + 1, size, size);
            using (var body = new SolidBrush(mainCol))
                g.FillEllipse(body, x, y, size, size);

            using (var strandDark = new Pen(shadowCol, 1.15f))
            {
                g.DrawArc(strandDark, x + 1, y + 2, size - 2, size - 4, -30, 150);
                g.DrawArc(strandDark, x + 2, y + 1, size - 4, size - 2, 110, 140);
            }
            using (var strandHi = new Pen(lightCol, 1.1f))
            {
                g.DrawArc(strandHi, x + 2, y + 1, size - 4, size - 5, 195, 130);
            }
            using (var outline = new Pen(PixelBorder, 1.2f))
                g.DrawEllipse(outline, x, y, size, size);
        }
        finally
        {
            g.SmoothingMode = prevSmooth;
        }
    }

    /// <summary>
    /// Icona dedicata per il pannello WooLoop: gomitolo di lana corallo con fili avvolti e piolino metallico.
    /// </summary>
    public static Bitmap CreateWooLoopPanelIcon(int size = 20)
    {
        var bmp = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Filo che esce in basso a destra
        using (var tailPen = new Pen(Color.FromArgb(228, 123, 101), 2.1f))
        {
            tailPen.StartCap = LineCap.Round;
            tailPen.EndCap = LineCap.Round;
            g.DrawArc(tailPen, size - 9, size - 8, 7, 6, 15, 165);
        }

        // Gomitolo centrale
        DrawMiniYarnBall(
            g,
            x: 2,
            y: 3,
            size: size - 6,
            mainCol: Color.FromArgb(228, 123, 101),
            lightCol: Color.FromArgb(252, 196, 184),
            shadowCol: Color.FromArgb(148, 66, 52));

        // Piolino metallico lucido in alto a destra
        using (var pinBorder = new SolidBrush(Color.FromArgb(18, 13, 12)))
            g.FillEllipse(pinBorder, size - 7, 1, 6, 6);
        using (var pinHead = new SolidBrush(Color.FromArgb(236, 224, 214)))
            g.FillEllipse(pinHead, size - 6, 2, 4, 4);

        return bmp;
    }

    /// <summary>
    /// Disegna un mini cubo isometrico 3D (usato come icona/indicatore nello stile Voxels 3D).
    /// </summary>
    public static void DrawMiniVoxelCube(Graphics g, int x, int y, int size, Color top, Color left, Color right)
    {
        int half = size / 2;
        int q = Math.Max(2, size / 4);

        Point[] topFace =
        {
            new(x + half, y),
            new(x + size, y + q),
            new(x + half, y + 2 * q),
            new(x, y + q)
        };
        Point[] leftFace =
        {
            new(x, y + q),
            new(x + half, y + 2 * q),
            new(x + half, y + size),
            new(x, y + size - q)
        };
        Point[] rightFace =
        {
            new(x + half, y + 2 * q),
            new(x + size, y + q),
            new(x + size, y + size - q),
            new(x + half, y + size)
        };

        using (var bTop = new SolidBrush(top))     g.FillPolygon(bTop, topFace);
        using (var bLeft = new SolidBrush(left))   g.FillPolygon(bLeft, leftFace);
        using (var bRight = new SolidBrush(right)) g.FillPolygon(bRight, rightFace);
        using var pen = new Pen(PixelBorder, 1.4f);
        g.DrawPolygon(pen, topFace);
        g.DrawPolygon(pen, leftFace);
        g.DrawPolygon(pen, rightFace);
    }

    /// <summary>
    /// Icona dedicata per il pannello Coloring Pixels (2D): libro/griglia pixel-art Oro con matita.
    /// </summary>
    public static Bitmap CreatePixelsPanelIcon(int size = 20)
    {
        var bmp = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;

        // Cornice libro Oro Libro Coloring Pixels
        using (var ink = new SolidBrush(Color.FromArgb(16, 14, 20)))
            g.FillRectangle(ink, 1, 1, size - 2, size - 2);
        using (var gold = new SolidBrush(Color.FromArgb(216, 178, 102)))
            g.FillRectangle(gold, 2, 2, size - 4, size - 4);

        // Mini griglia 2×2 pixel interni
        int half = (size - 6) / 2;
        using (var c1 = new SolidBrush(Color.FromArgb(224, 92, 100)))  g.FillRectangle(c1, 3, 3, half, half);
        using (var c2 = new SolidBrush(Color.FromArgb(244, 239, 230))) g.FillRectangle(c2, 3 + half, 3, half, half);
        using (var c3 = new SolidBrush(Color.FromArgb(108, 144, 226))) g.FillRectangle(c3, 3, 3 + half, half, half);
        using (var c4 = new SolidBrush(Color.FromArgb(94, 201, 130)))  g.FillRectangle(c4, 3 + half, 3 + half, half, half);

        // Griglia ink centrale
        using (var line = new SolidBrush(Color.FromArgb(24, 22, 30)))
        {
            g.FillRectangle(line, 3 + half, 3, 1, size - 6);
            g.FillRectangle(line, 3, 3 + half, size - 6, 1);
        }
        return bmp;
    }

    /// <summary>
    /// Icona dedicata per il pannello Coloring Voxels (3D): cubo isometrico 3D Smeraldo con scintilla dorata.
    /// </summary>
    public static Bitmap CreateVoxelPanelIcon(int size = 20)
    {
        var bmp = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        DrawMiniVoxelCube(
            g,
            x: 2,
            y: 1,
            size: size - 4,
            top: Color.FromArgb(180, 244, 200),
            left: Color.FromArgb(94, 201, 130),
            right: Color.FromArgb(50, 130, 78));
        using var spark = new SolidBrush(Color.FromArgb(255, 224, 112));
        g.FillRectangle(spark, size / 2 - 2, 4, 4, 2);
        return bmp;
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
