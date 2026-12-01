using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PixelBot;

/// <summary>
/// Palette basilare a 3 colori (Grafite Medio-Scuro, Argento Chiaro, Ciano Soft)
/// per uno stile Mod Menu coerente, pulito e leggibile.
/// </summary>
internal static class ModTheme
{
    // 1. Base Grafite Medio-Scuro (non troppo scuro)
    public static readonly Color Base         = Color.FromArgb(38, 42, 51);    // #262A33
    public static readonly Color Surface      = Color.FromArgb(47, 52, 63);    // #2F343F
    public static readonly Color SurfaceHover = Color.FromArgb(56, 62, 75);    // #383E4B
    public static readonly Color TrackOff     = Color.FromArgb(34, 38, 46);    // #22262E

    // 2. Neutro Argento / Testo e Linee Sottili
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

/// <summary>
/// Card arrotondata Mod Menu con bordo 1px delicato.
/// </summary>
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

/// <summary>
/// Riga stile Mod Menu con etichetta a sinistra e interruttore pill ON/OFF a destra.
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

        // Indicatore sinistro sottile quando attivo (classico stile Mod Menu)
        if (_checked)
        {
            using var bar = new SolidBrush(ModTheme.Accent);
            g.FillRectangle(bar, 0, 8, 2.5f, Height - 16);
        }

        // Testo voce mod
        Rectangle textRect = new Rectangle(12, 0, Width - 62, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            _checked ? ModTheme.Text : ModTheme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Interruttore Pill Switch a destra (34×18)
        int swW = 34;
        int swH = 18;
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

        // Pallino interno (thumb)
        int knobSize = 12;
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

/// <summary>
/// Pulsante arrotondato custom coerente con la palette a 3 colori.
/// </summary>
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

/// <summary>
/// Tab minimalista con barra inferiore Ciano (stile Mod Menu header).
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
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;

        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var bg = new SolidBrush(BackColor);
        g.FillRectangle(bg, ClientRectangle);

        Color textCol = _active ? ModTheme.Text : (_hovered ? ModTheme.Text : ModTheme.TextMuted);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            new Rectangle(0, 0, Width, Height - 2),
            textCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        if (_active)
        {
            using var bar = new SolidBrush(ModTheme.Accent);
            g.FillRectangle(bar, 16, Height - 2, Width - 32, 2);
        }
    }
}

/// <summary>
/// Barra di avanzamento sottile arrotondata.
/// </summary>
internal sealed class ModProgressBar : Control
{
    private int _percent;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Percent
    {
        get => _percent;
        set
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (_percent != clamped)
            {
                _percent = clamped;
                Invalidate();
            }
        }
    }

    public ModProgressBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Base;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var bg = new SolidBrush(BackColor);
        g.FillRectangle(bg, ClientRectangle);

        var trackRect = new RectangleF(0, 0, Width - 1, Height - 1);
        using var trackPath = ModTheme.CreateRoundedRect(trackRect, Height / 2f);
        using var trackBrush = new SolidBrush(ModTheme.Surface);
        g.FillPath(trackBrush, trackPath);

        if (_percent > 0)
        {
            float fillW = Math.Max(Height, ((Width - 1) * _percent) / 100f);
            var fillRect = new RectangleF(0, 0, fillW, Height - 1);
            using var fillPath = ModTheme.CreateRoundedRect(fillRect, Height / 2f);
            using var fillBrush = new SolidBrush(ModTheme.Accent);
            g.FillPath(fillBrush, fillPath);
        }
    }
}

/// <summary>
/// Controllo Dropdown 100% custom owner-drawn coerente con la palette a 3 colori Mod Menu.
/// </summary>
internal sealed class DarkDropdown : Control
{
    private readonly string[] _items;
    private int _selectedIndex;
    private bool _isHovered;
    private readonly ContextMenuStrip _menu;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SelectedItem
    {
        get => (_selectedIndex >= 0 && _selectedIndex < _items.Length) ? _items[_selectedIndex] : string.Empty;
        set
        {
            int idx = Array.IndexOf(_items, value);
            if (idx >= 0)
            {
                _selectedIndex = idx;
                Invalidate();
            }
        }
    }

    public DarkDropdown(string[] items, string initialSelected)
    {
        _items = items;
        _selectedIndex = Math.Max(0, Array.IndexOf(items, initialSelected));

        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = ModTheme.Surface,
            ForeColor = ModTheme.Text,
            Font = new Font("Segoe UI", 8.25f, FontStyle.Regular),
            Renderer = new ModMenuRenderer(),
            Padding = new Padding(1)
        };

        for (int i = 0; i < _items.Length; i++)
        {
            int captureIdx = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                ForeColor = ModTheme.Text,
                BackColor = ModTheme.Surface,
                Padding = new Padding(4, 3, 4, 3)
            };
            item.Click += (_, _) =>
            {
                _selectedIndex = captureIdx;
                Invalidate();
            };
            _menu.Items.Add(item);
        }

        MouseEnter += (_, _) => { _isHovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _isHovered = false; Invalidate(); };
        MouseDown  += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                foreach (ToolStripItem tsi in _menu.Items)
                    tsi.AutoSize = false;
                int itemWidth = Math.Max(92, Width - 2);
                foreach (ToolStripItem tsi in _menu.Items)
                    tsi.Size = new Size(itemWidth, 24);

                _menu.Show(this, new Point(0, Height + 2));
            }
        };
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var parentBrush = new SolidBrush(Parent?.BackColor ?? ModTheme.Surface);
        e.Graphics.FillRectangle(parentBrush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = ModTheme.CreateRoundedRect(rect, 6f);
        using var bgBrush = new SolidBrush(_isHovered ? ModTheme.SurfaceHover : ModTheme.Base);
        using var borderPen = new Pen(_isHovered ? ModTheme.Accent : ModTheme.Hairline, 1f);
        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);

        Rectangle textRect = new Rectangle(9, 0, Width - 24, Height);
        TextRenderer.DrawText(
            g,
            SelectedItem,
            Font,
            textRect,
            ModTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int cx = Width - 12;
        int cy = Height / 2;
        using var arrowPen = new Pen(ModTheme.Accent, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap   = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLines(arrowPen, new[]
        {
            new Point(cx - 3, cy - 1),
            new Point(cx,     cy + 2),
            new Point(cx + 3, cy - 1)
        });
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
