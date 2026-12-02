using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Selettore visivo a icone pixel-art per gli Eventi Stagionali & Anti-Neve.
/// </summary>
internal sealed class EventIconPicker : Control
{
    private readonly record struct EventDef(int Code, string TipText);

    private readonly EventDef[] _events;
    private readonly ModToolTip? _toolTip;
    private int _selectedCode = -1;
    private int _hoverIdx = -1;

    public event Action<int>? EventSelected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedCode
    {
        get => _selectedCode;
        set
        {
            if (_selectedCode != value)
            {
                _selectedCode = value;
                Invalidate();
            }
        }
    }

    public EventIconPicker(bool includeDiwali, ModToolTip? toolTip)
    {
        _toolTip = toolTip;
        _events = includeDiwali
            ? new EventDef[]
              {
                  new(-1, "Auto — evento stagionale automatico del gioco"),
                  new(0,  "Nessuno (Anti-Neve) — disattiva neve e particelle"),
                  new(1,  "Halloween — tema e decorazioni Halloween"),
                  new(2,  "Natale — neve e tema natalizio"),
                  new(3,  "San Valentino — cuori e tema romantico"),
                  new(4,  "San Patrizio — trifogli e tema irlandese"),
                  new(5,  "Diwali — luci e tema Diwali"),
                  new(6,  "Pasqua — uova e tema primaverile"),
                  new(7,  "Founders — festa degli sviluppatori")
              }
            : new EventDef[]
              {
                  new(-1, "Auto — evento stagionale automatico del gioco"),
                  new(0,  "Nessuno (Anti-Neve) — disattiva neve e particelle"),
                  new(1,  "Halloween — tema e decorazioni Halloween"),
                  new(2,  "Natale — neve e tema natalizio"),
                  new(3,  "San Valentino — cuori e tema romantico"),
                  new(4,  "San Patrizio — trifogli e tema irlandese"),
                  new(6,  "Pasqua — uova e tema primaverile"),
                  new(7,  "Founders — festa degli sviluppatori")
              };

        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        MouseMove  += OnPickerMouseMove;
        MouseLeave += (_, _) => { _hoverIdx = -1; Invalidate(); };
        MouseDown  += OnPickerMouseDown;
    }

    private Rectangle GetItemRect(int idx)
    {
        int n = _events.Length;
        int gap = n <= 8 ? 4 : 3;
        int w = (Width - gap * (n - 1)) / n;
        int totalW = n * w + (n - 1) * gap;
        int startX = (Width - totalW) / 2;
        return new Rectangle(startX + idx * (w + gap), 0, w, Height);
    }

    private int HitTest(Point pt)
    {
        for (int i = 0; i < _events.Length; i++)
            if (GetItemRect(i).Contains(pt)) return i;
        return -1;
    }

    private void OnPickerMouseMove(object? sender, MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        if (idx != _hoverIdx)
        {
            _hoverIdx = idx;
            if (_toolTip != null && idx >= 0)
                _toolTip.SetToolTip(this, _events[idx].TipText);
            Invalidate();
        }
    }

    private void OnPickerMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.Location);
        if (idx < 0) return;

        _selectedCode = _events[idx].Code;
        Invalidate();
        EventSelected?.Invoke(_selectedCode);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var bg = new SolidBrush(Parent?.BackColor ?? ModTheme.Surface);
        e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;

        for (int i = 0; i < _events.Length; i++)
        {
            EventDef ev = _events[i];
            Rectangle r = GetItemRect(i);
            bool sel = ev.Code == _selectedCode;
            bool hov = i == _hoverIdx;

            Color fill   = sel ? ModTheme.Accent : (hov ? ModTheme.SurfaceHover : ModTheme.TrackOff);
            Color light  = sel ? ModTheme.AccentLight : (hov ? ModTheme.Accent : ModTheme.BevelLight);
            Color shadow = sel ? ModTheme.AccentShadow : ModTheme.BevelShadow;
            ModTheme.DrawPixelBevelBox(g, r, fill, light, shadow, shadowDepth: 2);

            DrawEventGlyph(g, r, ev.Code, sel);
        }
    }

    private static void DrawEventGlyph(Graphics g, Rectangle r, int code, bool selected)
    {
        Rectangle face = ModTheme.GetContentFaceRect(r, shadowDepth: 2);
        int cx = face.X + face.Width / 2;
        int cy = face.Y + face.Height / 2;
        Color inkBack = Color.FromArgb(18, 20, 22);

        switch (code)
        {
            case -1: // Auto ("A" pulita centrata sulla faccia del blocco)
            {
                using var f = new Font("Consolas", 8.5f, FontStyle.Bold);
                TextRenderer.DrawText(
                    g, "A", f,
                    face,
                    selected ? ModTheme.TextOnAccent : ModTheme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                break;
            }
            case 0: // Nessuno / Anti-Neve (cerchio barrato)
            {
                Color col = selected ? ModTheme.TextOnAccent : Color.FromArgb(242, 98, 98);
                using var pen = new Pen(col, 2f);
                g.DrawEllipse(pen, cx - 5, cy - 5, 10, 10);
                g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                break;
            }
            case 1: // Halloween (zucca arancione con base ink)
            {
                using (var bg = new SolidBrush(inkBack)) g.FillRectangle(bg, cx - 6, cy - 4, 12, 10);
                using var stem = new SolidBrush(Color.FromArgb(98, 212, 112));
                g.FillRectangle(stem, cx - 1, cy - 6, 2, 3);
                using var body = new SolidBrush(Color.FromArgb(246, 138, 44));
                g.FillRectangle(body, cx - 5, cy - 3, 10, 8);
                using var eye = new SolidBrush(inkBack);
                g.FillRectangle(eye, cx - 3, cy - 1, 2, 2);
                g.FillRectangle(eye, cx + 1, cy - 1, 2, 2);
                g.FillRectangle(eye, cx - 2, cy + 2, 4, 1);
                break;
            }
            case 2: // Natale (fiocco di neve ghiaccio)
            {
                Color col = selected ? ModTheme.TextOnAccent : Color.FromArgb(148, 228, 255);
                using var br = new SolidBrush(col);
                g.FillRectangle(br, cx - 1, cy - 6, 2, 12);
                g.FillRectangle(br, cx - 6, cy - 1, 12, 2);
                g.FillRectangle(br, cx - 4, cy - 4, 2, 2);
                g.FillRectangle(br, cx + 2, cy - 4, 2, 2);
                g.FillRectangle(br, cx - 4, cy + 2, 2, 2);
                g.FillRectangle(br, cx + 2, cy + 2, 2, 2);
                break;
            }
            case 3: // S. Valentino (cuore rosso contornato)
            {
                using (var sh = new SolidBrush(inkBack)) g.FillRectangle(sh, cx - 5, cy - 1, 10, 4);
                using var br = new SolidBrush(Color.FromArgb(242, 74, 102));
                g.FillRectangle(br, cx - 5, cy - 4, 4, 4);
                g.FillRectangle(br, cx + 1, cy - 4, 4, 4);
                g.FillRectangle(br, cx - 5, cy - 2, 10, 3);
                g.FillRectangle(br, cx - 3, cy + 1, 6, 2);
                g.FillRectangle(br, cx - 1, cy + 3, 2, 2);
                break;
            }
            case 4: // S. Patrizio (trifoglio verde ad alto contrasto)
            {
                Color col = selected ? ModTheme.TextOnAccent : Color.FromArgb(94, 224, 130);
                using var br = new SolidBrush(col);
                g.FillRectangle(br, cx - 2, cy - 6, 4, 4);
                g.FillRectangle(br, cx - 6, cy - 2, 4, 4);
                g.FillRectangle(br, cx + 2, cy - 2, 4, 4);
                g.FillRectangle(br, cx - 2, cy - 2, 4, 4);
                g.FillRectangle(br, cx - 1, cy + 2, 2, 4);
                break;
            }
            case 5: // Diwali (fiamma lampada dorata)
            {
                using var flame = new SolidBrush(Color.FromArgb(255, 214, 74));
                g.FillRectangle(flame, cx - 1, cy - 6, 2, 3);
                g.FillRectangle(flame, cx - 2, cy - 3, 4, 4);
                using var bowl = new SolidBrush(Color.FromArgb(228, 104, 56));
                g.FillRectangle(bowl, cx - 5, cy + 1, 10, 3);
                g.FillRectangle(bowl, cx - 3, cy + 4, 6, 2);
                break;
            }
            case 6: // Pasqua (uovo pastello a strisce con contorno ink)
            {
                using (var bg = new SolidBrush(inkBack)) g.FillRectangle(bg, cx - 5, cy - 5, 10, 10);
                using var egg = new SolidBrush(Color.FromArgb(246, 174, 220));
                g.FillRectangle(egg, cx - 3, cy - 6, 6, 2);
                g.FillRectangle(egg, cx - 4, cy - 4, 8, 8);
                g.FillRectangle(egg, cx - 3, cy + 4, 6, 2);
                using var stripe = new SolidBrush(Color.FromArgb(130, 228, 246));
                g.FillRectangle(stripe, cx - 4, cy - 1, 8, 2);
                using var dot = new SolidBrush(Color.FromArgb(255, 234, 120));
                g.FillRectangle(dot, cx - 1, cy - 4, 2, 2);
                break;
            }
            case 7: // Founders (stella dorata)
            {
                Color col = selected ? ModTheme.TextOnAccent : Color.FromArgb(255, 218, 88);
                using var br = new SolidBrush(col);
                g.FillRectangle(br, cx - 1, cy - 6, 2, 12);
                g.FillRectangle(br, cx - 6, cy - 1, 12, 2);
                g.FillRectangle(br, cx - 3, cy - 3, 6, 6);
                break;
            }
        }
    }
}
