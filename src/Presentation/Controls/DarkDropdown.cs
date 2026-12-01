using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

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
