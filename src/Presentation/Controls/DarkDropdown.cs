using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Dropdown 100% custom in stile pixel-art Coloring Pixels.
/// </summary>
internal sealed class DarkDropdown : Control
{
    private readonly string[] _items;
    private int _selectedIndex;
    private bool _isHovered;
    private readonly ContextMenuStrip _menu;

    public event Action<string>? SelectionChanged;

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
        Font = new Font("Consolas", 8.75f, FontStyle.Bold);

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = ModTheme.Surface,
            ForeColor = ModTheme.Text,
            Font = new Font("Consolas", 8.75f, FontStyle.Bold),
            Renderer = new ModMenuRenderer(),
            Padding = new Padding(2)
        };

        for (int i = 0; i < _items.Length; i++)
        {
            int captureIdx = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                ForeColor = ModTheme.Text,
                BackColor = ModTheme.Surface,
                Padding = new Padding(6, 4, 6, 4)
            };
            item.Click += (_, _) =>
            {
                _selectedIndex = captureIdx;
                Invalidate();
                SelectionChanged?.Invoke(SelectedItem);
            };
            _menu.Items.Add(item);
        }

        MouseEnter += (_, _) => { _isHovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _isHovered = false; Invalidate(); };
        MouseDown  += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                RefreshTheme();
                foreach (ToolStripItem tsi in _menu.Items)
                    tsi.AutoSize = false;
                int itemWidth = Math.Max(104, Width - 2);
                foreach (ToolStripItem tsi in _menu.Items)
                    tsi.Size = new Size(itemWidth, 26);

                _menu.Show(this, new Point(0, Height + 2));
            }
        };
    }

    public void RefreshTheme()
    {
        _menu.BackColor = ModTheme.Surface;
        _menu.ForeColor = ModTheme.Text;
        _menu.Renderer  = new ModMenuRenderer();
        foreach (ToolStripItem tsi in _menu.Items)
        {
            tsi.BackColor = ModTheme.Surface;
            tsi.ForeColor = ModTheme.Text;
        }
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var parentBrush = new SolidBrush(Parent?.BackColor ?? ModTheme.Surface);
        e.Graphics.FillRectangle(parentBrush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;

        ModTheme.DrawPixelBevelBox(
            g,
            ClientRectangle,
            _isHovered ? ModTheme.SurfaceHover : ModTheme.TrackOff,
            _isHovered ? ModTheme.Accent : ModTheme.BevelLight,
            ModTheme.BevelShadow,
            shadowDepth: 2);

        Rectangle textRect = new Rectangle(9, 0, Width - 26, Height - 1);
        TextRenderer.DrawText(
            g,
            SelectedItem,
            Font,
            textRect,
            ModTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Freccia pixel-art Oro a gradini
        int cx = Width - 14;
        int cy = (Height / 2) - 2;
        using var arrow = new SolidBrush(ModTheme.Accent);
        g.FillRectangle(arrow, cx - 4, cy,     9, 2);
        g.FillRectangle(arrow, cx - 2, cy + 2, 5, 2);
        g.FillRectangle(arrow, cx,     cy + 4, 1, 2);
    }
}
