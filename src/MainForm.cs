using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace PixelBot;

/// <summary>
/// Controllo Dropdown 100% custom owner-drawn in stile Dark HUD.
/// Elimina i bordi bianchi e il pulsante freccia bianco del ComboBox nativo Win32.
/// </summary>
internal sealed class DarkDropdown : Control
{
    private static readonly Color BgNormal   = Color.FromArgb(35, 39, 54);
    private static readonly Color BgHover    = Color.FromArgb(43, 48, 66);
    private static readonly Color BorderNorm = Color.FromArgb(48, 54, 74);
    private static readonly Color BorderHov  = Color.FromArgb(99, 102, 241);
    private static readonly Color TextCol    = Color.FromArgb(243, 244, 246);
    private static readonly Color ArrowCol   = Color.FromArgb(129, 140, 248);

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
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = Color.FromArgb(26, 29, 40),
            ForeColor = TextCol,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Renderer = new DarkMenuRenderer(),
            Padding = new Padding(1)
        };

        for (int i = 0; i < _items.Length; i++)
        {
            int captureIdx = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                ForeColor = TextCol,
                BackColor = Color.FromArgb(26, 29, 40),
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
                int itemWidth = Math.Max(130, Width - 2);
                foreach (ToolStripItem tsi in _menu.Items)
                    tsi.Size = new Size(itemWidth, 26);

                _menu.Show(this, new Point(0, Height));
            }
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bgBrush = new SolidBrush(_isHovered ? BgHover : BgNormal))
        {
            g.FillRectangle(bgBrush, 0, 0, Width, Height);
        }

        using (var borderPen = new Pen(_isHovered ? BorderHov : BorderNorm, 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        Rectangle textRect = new Rectangle(8, 0, Width - 26, Height);
        TextRenderer.DrawText(
            g,
            SelectedItem,
            Font,
            textRect,
            TextCol,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int cx = Width - 14;
        int cy = Height / 2;
        using var arrowPen = new Pen(ArrowCol, 1.8f)
        {
            StartCap = LineCap.Round,
            EndCap   = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLines(arrowPen, new[]
        {
            new Point(cx - 4, cy - 2),
            new Point(cx,     cy + 2),
            new Point(cx + 4, cy - 2)
        });
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Color.FromArgb(243, 244, 246);
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color MenuBg        = Color.FromArgb(26, 29, 40);
        private static readonly Color MenuBorderCol = Color.FromArgb(65, 72, 98);
        private static readonly Color ItemHover     = Color.FromArgb(99, 102, 241);

        public override Color ToolStripDropDownBackground => MenuBg;
        public override Color MenuBorder => MenuBorderCol;
        public override Color MenuItemBorder => ItemHover;
        public override Color MenuItemSelected => ItemHover;
        public override Color MenuItemSelectedGradientBegin => ItemHover;
        public override Color MenuItemSelectedGradientEnd => ItemHover;
        public override Color ImageMarginGradientBegin => MenuBg;
        public override Color ImageMarginGradientMiddle => MenuBg;
        public override Color ImageMarginGradientEnd => MenuBg;
    }
}

internal sealed class MainForm : Form
{
    private const int HOTKEY_ID_TOGGLE_GUI    = 1001;
    private const int HOTKEY_ID_EMERGENCY     = 1002;
    private const int HOTKEY_ID_AUTOCALIB     = 1003;
    private const int HOTKEY_ID_RESET         = 1004;
    private const int HOTKEY_ID_STARTSTOP     = 1005;
    private const int HOTKEY_ID_STARTSTOP_ALT = 1006;

    // Palette Colori Dark Minimalist HUD
    private static readonly Color ColBg         = Color.FromArgb(18, 20, 28);
    private static readonly Color ColCard       = Color.FromArgb(26, 29, 40);
    private static readonly Color ColInput      = Color.FromArgb(35, 39, 54);
    private static readonly Color ColBorder     = Color.FromArgb(48, 54, 74);
    private static readonly Color ColAccent     = Color.FromArgb(99, 102, 241);  // Indigo
    private static readonly Color ColAccentHov  = Color.FromArgb(129, 140, 248);
    private static readonly Color ColSecondary  = Color.FromArgb(42, 47, 64);
    private static readonly Color ColTextMain   = Color.FromArgb(243, 244, 246);
    private static readonly Color ColTextMuted  = Color.FromArgb(156, 163, 175);
    private static readonly Color ColEmerald    = Color.FromArgb(16, 185, 129);
    private static readonly Color ColAmber      = Color.FromArgb(245, 158, 11);

    private readonly AppConfig _config = new();
    private readonly BotEngine _bot = new();

    private CanvasAnalysisResult? _currentAnalysis;
    private IntPtr _lastGameHwnd = IntPtr.Zero;

    // Navigazione Pill
    private readonly Button _pillBot  = new();
    private readonly Button _pillKeys = new();
    private readonly Panel _viewBot   = new();
    private readonly Panel _viewKeys  = new();

    // Controlli Vista Bot
    private readonly TextBox _txtGrid = new();
    private readonly TextBox _txtColors = new();
    private DarkDropdown _ddSpeed = null!;
    private DarkDropdown _ddColorSwitch = null!;
    private Button _btnAutoCalib = null!;
    private Button _btnReset = null!;
    private readonly Label _lblStatusDot = new();
    private readonly Label _lblCalibStatus = new();
    private readonly Label _lblCoords = new();
    private readonly Panel _progressTrack = new();
    private readonly Panel _progressFill = new();
    private readonly Label _lblProgress = new();

    // Controlli Vista Tasti (4 Scorciatoie Interattive: F1, F2, \, N)
    private readonly Button _btnKeyAuto   = new();
    private readonly Button _btnKeyReset  = new();
    private readonly Button _btnKeyStart  = new();
    private readonly Button _btnKeyToggle = new();
    private Button? _recordingButton;

    public MainForm()
    {
        Text = AppConfig.AppTitle;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(276, 350);
        BackColor = ColBg;
        ForeColor = ColTextMain;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "PixelBot.ico");
        if (File.Exists(iconPath))
        {
            try { Icon = new Icon(iconPath); } catch { }
        }

        Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(Math.Max(20, workingArea.Right - Width - 20), 24);

        BuildMinimalUi();

        _bot.ProgressChanged += OnBotProgressChanged;
        _bot.Finished += OnBotFinished;

        HandleCreated += (_, _) => NativeMethods.EnableRoundedCorners(Handle);
        Shown += (_, _) => RegisterAllHotkeys();
        KeyDown += OnFormKeyDown;
        FormClosing += (_, _) =>
        {
            _bot.Stop();
            UnregisterAllHotkeys();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(ColBorder, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    private void BuildMinimalUi()
    {
        // ── HEADER BAR DRAGGABILE CON ICONA PIXEL-ART REALE ──────────────────
        var header = new Panel
        {
            Location = new Point(1, 1),
            Size = new Size(Width - 2, 36),
            BackColor = ColBg,
            Cursor = Cursors.SizeAll
        };
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };

        var picIcon = new PictureBox
        {
            Location = new Point(14, 9),
            Size = new Size(18, 18),
            SizeMode = PictureBoxSizeMode.StretchImage,
            BackColor = Color.Transparent,
            Cursor = Cursors.SizeAll
        };
        if (Icon != null)
        {
            try { picIcon.Image = new Icon(Icon, 32, 32).ToBitmap(); } catch { }
        }
        picIcon.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Controls.Add(picIcon);

        var lblTitle = new Label
        {
            Text = "PixelBot",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = ColTextMain,
            Location = new Point(36, 8),
            Size = new Size(68, 20),
            Cursor = Cursors.SizeAll
        };
        lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Controls.Add(lblTitle);

        var lblBadge = new Label
        {
            Text = "v" + AppConfig.AppVersion,
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = ColAccentHov,
            BackColor = ColCard,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(106, 10),
            Size = new Size(48, 17)
        };
        lblBadge.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Controls.Add(lblBadge);

        var btnHide = CreateHeaderIconButton("—", new Point(Width - 62, 6), ColSecondary);
        btnHide.Click += (_, _) => HideAppWindow();
        header.Controls.Add(btnHide);

        var btnClose = CreateHeaderIconButton("✕", new Point(Width - 32, 6), Color.FromArgb(185, 28, 28));
        btnClose.Click += (_, _) => Close();
        header.Controls.Add(btnClose);

        Controls.Add(header);

        // ── PILL SWITCHER (Controlli | Scorciatoie) ───────────────────────────
        var pillContainer = new Panel
        {
            Location = new Point(14, 41),
            Size = new Size(Width - 28, 30),
            BackColor = ColCard
        };

        ConfigurePillButton(_pillBot, "✦  Controlli", new Point(3, 3), new Size(120, 24), active: true);
        _pillBot.Click += (_, _) => SwitchView(showBot: true);

        ConfigurePillButton(_pillKeys, "⌨  Scorciatoie", new Point(125, 3), new Size(120, 24), active: false);
        _pillKeys.Click += (_, _) => SwitchView(showBot: false);

        pillContainer.Controls.Add(_pillBot);
        pillContainer.Controls.Add(_pillKeys);
        Controls.Add(pillContainer);

        // ── VISTA 1: BOT & AUTOCALIBRAZIONE ───────────────────────────────────
        _viewBot.Location = new Point(14, 78);
        _viewBot.Size = new Size(Width - 28, 226);
        _viewBot.BackColor = ColBg;

        // Riga 1: Griglia & Colori
        _viewBot.Controls.Add(CreateMutedLabel("GRIGLIA (NxM)", new Point(2, 0), new Size(118, 14)));
        _viewBot.Controls.Add(CreateMutedLabel("N. COLORI", new Point(130, 0), new Size(118, 14)));

        var pnlGridWrap = CreateInputWrapper(new Point(0, 16), new Size(118, 28), _txtGrid, _config.Grid);
        var pnlColWrap  = CreateInputWrapper(new Point(130, 16), new Size(118, 28), _txtColors, _config.Colors);
        _viewBot.Controls.Add(pnlGridWrap);
        _viewBot.Controls.Add(pnlColWrap);

        // Riga 2: Velocità & Cambio Colore (Custom DarkDropdown)
        _viewBot.Controls.Add(CreateMutedLabel("VELOCITÀ", new Point(2, 52), new Size(118, 14)));
        _viewBot.Controls.Add(CreateMutedLabel("CAMBIO COLORE", new Point(130, 52), new Size(118, 14)));

        _ddSpeed = new DarkDropdown(new[]
        {
            "0.50x (Lento)", "0.75x", "1.0x (Originale)", "1.25x", "1.50x", "2.0x", "3.0x (Max)"
        }, _config.Speed)
        {
            Location = new Point(0, 68),
            Size = new Size(118, 28)
        };
        _viewBot.Controls.Add(_ddSpeed);

        _ddColorSwitch = new DarkDropdown(new[]
        {
            "Auto (Gioco)", "Rotellina Giù", "Rotellina Su", "Freccia Destra"
        }, _config.ColorSwitch)
        {
            Location = new Point(130, 68),
            Size = new Size(118, 28)
        };
        _viewBot.Controls.Add(_ddColorSwitch);

        // Card Stato Calibrazione + Pulsanti Rapidi (F1 e F2)
        var statusCard = new Panel
        {
            Location = new Point(0, 106),
            Size = new Size(248, 68),
            BackColor = ColCard
        };
        statusCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ColBorder, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, statusCard.Width - 1, statusCard.Height - 1);
        };

        _lblStatusDot.Text = "●";
        _lblStatusDot.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblStatusDot.ForeColor = ColAmber;
        _lblStatusDot.Location = new Point(8, 7);
        _lblStatusDot.Size = new Size(16, 16);
        statusCard.Controls.Add(_lblStatusDot);

        _lblCalibStatus.Text = "Pronto (AutoCalibra all'avvio)";
        _lblCalibStatus.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        _lblCalibStatus.ForeColor = ColTextMain;
        _lblCalibStatus.Location = new Point(25, 7);
        _lblCalibStatus.Size = new Size(216, 16);
        statusCard.Controls.Add(_lblCalibStatus);

        _lblCoords.Text = "Rilevamento sagoma CV automatico";
        _lblCoords.Font = new Font("Segoe UI", 7.5f);
        _lblCoords.ForeColor = ColTextMuted;
        _lblCoords.Location = new Point(25, 23);
        _lblCoords.Size = new Size(216, 14);
        statusCard.Controls.Add(_lblCoords);

        _btnAutoCalib = CreateFlatButton($"✦  AutoCalibra ({_config.HK_Auto})", new Point(8, 40), new Size(150, 22), ColSecondary, ColBorder);
        _btnAutoCalib.Font = new Font("Segoe UI", 7.75f, FontStyle.Bold);
        _btnAutoCalib.Click += (_, _) => RunAutoCalibrate(hideWindow: true);
        statusCard.Controls.Add(_btnAutoCalib);

        _btnReset = CreateFlatButton($"↺  Reset ({_config.HK_Reset})", new Point(164, 40), new Size(76, 22), ColSecondary, ColBorder);
        _btnReset.Font = new Font("Segoe UI", 7.75f, FontStyle.Bold);
        _btnReset.Click += (_, _) => ResetCalibration();
        statusCard.Controls.Add(_btnReset);

        _viewBot.Controls.Add(statusCard);

        // Pulsante Primario AVVIA
        var btnStart = CreateFlatButton("▶   AVVIA COLORAZIONE", new Point(0, 184), new Size(248, 36), ColAccent, ColAccentHov);
        btnStart.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        btnStart.Click += (_, _) => ToggleStartStop();
        _viewBot.Controls.Add(btnStart);

        Controls.Add(_viewBot);

        // ── VISTA 2: 4 SCORCIATOIE INTERATTIVE (F1 / F2 / \ / N) ──────────────
        _viewKeys.Location = new Point(14, 78);
        _viewKeys.Size = new Size(Width - 28, 226);
        _viewKeys.BackColor = ColBg;
        _viewKeys.Visible = false;

        _viewKeys.Controls.Add(CreateMutedLabel("CLICCA SUL TASTO E PREMI UNA SCORCIATOIA", new Point(2, 0), new Size(244, 14)));

        AddKeyRecorderRow(_viewKeys, "1. AutoCalibra CV",     _btnKeyAuto,   _config.HK_Auto,      y: 20);
        AddKeyRecorderRow(_viewKeys, "2. Reset Calibrazione", _btnKeyReset,  _config.HK_Reset,     y: 54);
        AddKeyRecorderRow(_viewKeys, "Avvia / Ferma Bot",     _btnKeyStart,  _config.HK_Start,     y: 88);
        AddKeyRecorderRow(_viewKeys, "Mostra / Nascondi App", _btnKeyToggle, _config.HK_ToggleGui, y: 122);

        var btnSaveKeys = CreateFlatButton("✓   SALVA SCORCIATOIE", new Point(0, 162), new Size(248, 34), ColAccent, ColAccentHov);
        btnSaveKeys.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        btnSaveKeys.Click += (_, _) => SaveAndApplyHotkeys();
        _viewKeys.Controls.Add(btnSaveKeys);

        var lblKeyHint = new Label
        {
            Text = "Da nascosta sono attivi solo Avvia (\\) e Mostra (N)",
            Font = new Font("Segoe UI", 7.4f),
            ForeColor = ColTextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(0, 202),
            Size = new Size(248, 16)
        };
        _viewKeys.Controls.Add(lblKeyHint);

        Controls.Add(_viewKeys);

        // ── FOOTER: PROGRESS BAR SLIM & STATUS ────────────────────────────────
        _progressTrack.Location = new Point(14, 312);
        _progressTrack.Size = new Size(248, 5);
        _progressTrack.BackColor = ColCard;

        _progressFill.Location = new Point(0, 0);
        _progressFill.Size = new Size(0, 5);
        _progressFill.BackColor = ColAccent;
        _progressTrack.Controls.Add(_progressFill);
        Controls.Add(_progressTrack);

        UpdateFooterStatusText();
        _lblProgress.Font = new Font("Segoe UI", 7.75f);
        _lblProgress.ForeColor = ColTextMuted;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(14, 322);
        _lblProgress.Size = new Size(248, 16);
        Controls.Add(_lblProgress);
    }

    private void UpdateFooterStatusText()
    {
        _lblProgress.Text = $"Premi {_config.HK_Start} per avviare  •  {_config.HK_ToggleGui} nasconde  •  ESC stop";
        if (_btnAutoCalib != null)
            _btnAutoCalib.Text = $"✦  AutoCalibra ({_config.HK_Auto})";
        if (_btnReset != null)
            _btnReset.Text = $"↺  Reset ({_config.HK_Reset})";
    }

    private void SwitchView(bool showBot)
    {
        _recordingButton = null;
        _viewBot.Visible = showBot;
        _viewKeys.Visible = !showBot;
        ConfigurePillButton(_pillBot,  "✦  Controlli",   _pillBot.Location,  _pillBot.Size,  active: showBot);
        ConfigurePillButton(_pillKeys, "⌨  Scorciatoie", _pillKeys.Location, _pillKeys.Size, active: !showBot);
    }

    private static Button CreateHeaderIconButton(string text, Point loc, Color hoverColor)
    {
        var btn = new Button
        {
            Text = text,
            Location = loc,
            Size = new Size(26, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = ColBg,
            ForeColor = ColTextMuted,
            Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hoverColor;
        btn.MouseEnter += (_, _) => btn.ForeColor = Color.White;
        btn.MouseLeave += (_, _) => btn.ForeColor = ColTextMuted;
        return btn;
    }

    private static void ConfigurePillButton(Button btn, string text, Point loc, Size size, bool active)
    {
        btn.Text = text;
        btn.Location = loc;
        btn.Size = size;
        btn.FlatStyle = FlatStyle.Flat;
        btn.Font = new Font("Segoe UI", 8.25f, active ? FontStyle.Bold : FontStyle.Regular);
        btn.BackColor = active ? ColAccent : ColCard;
        btn.ForeColor = active ? Color.White : ColTextMuted;
        btn.Cursor = Cursors.Hand;
        btn.TabStop = false;
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = active ? ColAccentHov : ColSecondary;
    }

    private static Label CreateMutedLabel(string text, Point loc, Size size)
    {
        return new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 7.25f, FontStyle.Bold),
            ForeColor = ColTextMuted,
            Location = loc,
            Size = size
        };
    }

    private static Panel CreateInputWrapper(Point loc, Size size, TextBox txt, string initialValue)
    {
        var wrap = new Panel
        {
            Location = loc,
            Size = size,
            BackColor = ColInput
        };
        wrap.Paint += (_, e) =>
        {
            using var pen = new Pen(ColBorder, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, wrap.Width - 1, wrap.Height - 1);
        };

        txt.Text = initialValue;
        txt.BorderStyle = BorderStyle.None;
        txt.BackColor = ColInput;
        txt.ForeColor = ColTextMain;
        txt.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        txt.TextAlign = HorizontalAlignment.Center;
        txt.Location = new Point(6, 5);
        txt.Size = new Size(size.Width - 12, 18);
        wrap.Controls.Add(txt);
        return wrap;
    }

    private static Button CreateFlatButton(string text, Point loc, Size size, Color bg, Color hover)
    {
        var btn = new Button
        {
            Text = text,
            Location = loc,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hover;
        return btn;
    }

    private void AddKeyRecorderRow(Panel parent, string labelText, Button keyBtn, string currentKey, int y)
    {
        var lbl = new Label
        {
            Text = labelText,
            Font = new Font("Segoe UI", 8.25f),
            ForeColor = ColTextMain,
            Location = new Point(2, y + 4),
            Size = new Size(134, 20)
        };
        parent.Controls.Add(lbl);

        keyBtn.Text = currentKey.ToUpperInvariant();
        keyBtn.Location = new Point(140, y);
        keyBtn.Size = new Size(108, 26);
        keyBtn.FlatStyle = FlatStyle.Flat;
        keyBtn.BackColor = ColInput;
        keyBtn.ForeColor = ColAccentHov;
        keyBtn.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        keyBtn.Cursor = Cursors.Hand;
        keyBtn.FlatAppearance.BorderColor = ColBorder;
        keyBtn.FlatAppearance.BorderSize = 1;
        keyBtn.Click += (_, _) =>
        {
            _recordingButton = keyBtn;
            keyBtn.Text = "Premi tasto...";
            keyBtn.BackColor = ColAccent;
            keyBtn.ForeColor = Color.White;
        };
        parent.Controls.Add(keyBtn);
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (_recordingButton == null)
            return;

        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode != Keys.Escape && e.KeyCode != Keys.ShiftKey && e.KeyCode != Keys.ControlKey && e.KeyCode != Keys.Menu)
        {
            _recordingButton.Text = AppConfig.FormatKeyForDisplay(e.KeyCode);
        }
        else if (_recordingButton == _btnKeyStart)
        {
            _recordingButton.Text = _config.HK_Start.ToUpperInvariant();
        }
        else if (_recordingButton == _btnKeyAuto)
        {
            _recordingButton.Text = _config.HK_Auto.ToUpperInvariant();
        }
        else if (_recordingButton == _btnKeyReset)
        {
            _recordingButton.Text = _config.HK_Reset.ToUpperInvariant();
        }
        else if (_recordingButton == _btnKeyToggle)
        {
            _recordingButton.Text = _config.HK_ToggleGui.ToUpperInvariant();
        }

        _recordingButton.BackColor = ColInput;
        _recordingButton.ForeColor = ColAccentHov;
        _recordingButton = null;
    }

    private void SetProgressPercent(int pct)
    {
        int clamped = Math.Clamp(pct, 0, 100);
        _progressFill.Width = (int)Math.Round((_progressTrack.Width * clamped) / 100.0);
    }

    private void SyncConfigFromUi()
    {
        _config.Grid        = _txtGrid.Text.Trim();
        _config.Colors      = _txtColors.Text.Trim();
        _config.Speed       = string.IsNullOrEmpty(_ddSpeed.SelectedItem) ? "1.0x (Originale)" : _ddSpeed.SelectedItem;
        _config.ColorSwitch = string.IsNullOrEmpty(_ddColorSwitch.SelectedItem) ? "Auto (Gioco)" : _ddColorSwitch.SelectedItem;

        if (!string.IsNullOrWhiteSpace(_btnKeyAuto.Text) && !_btnKeyAuto.Text.StartsWith("Premi"))
            _config.HK_Auto = _btnKeyAuto.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyReset.Text) && !_btnKeyReset.Text.StartsWith("Premi"))
            _config.HK_Reset = _btnKeyReset.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyStart.Text) && !_btnKeyStart.Text.StartsWith("Premi"))
            _config.HK_Start = _btnKeyStart.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyToggle.Text) && !_btnKeyToggle.Text.StartsWith("Premi"))
            _config.HK_ToggleGui = _btnKeyToggle.Text.Trim().ToUpperInvariant();
    }

    /// <summary>
    /// Registra le hotkey globali.
    /// Quando la finestra è NASCOSTA (!Visible), disabilita completamente F1 (AutoCalibra) e F2 (Reset),
    /// lasciando attivi ESCLUSIVAMENTE il tasto per mostrare la finestra (N) e il tasto di avvio (\) + ESC.
    /// </summary>
    private void RegisterAllHotkeys()
    {
        UnregisterAllHotkeys();

        Keys kStart  = AppConfig.ParseKey(_config.HK_Start,     Keys.Oem5);
        Keys kToggle = AppConfig.ParseKey(_config.HK_ToggleGui, Keys.N);

        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_STARTSTOP,  0, (uint)kStart);
        if (kStart == Keys.Oem5)
        {
            // Supporta anche il secondo codice backslash ISO sulle tastiere italiane
            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_STARTSTOP_ALT, 0, (uint)Keys.OemBackslash);
        }

        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_TOGGLE_GUI, 0, (uint)kToggle);
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_EMERGENCY,  0, (uint)Keys.Escape);

        // Registra F1 (AutoCalibra) e F2 (Reset) SOLO quando la finestra è visibile!
        if (Visible)
        {
            Keys kAuto  = AppConfig.ParseKey(_config.HK_Auto,  Keys.F1);
            Keys kReset = AppConfig.ParseKey(_config.HK_Reset, Keys.F2);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_AUTOCALIB, 0, (uint)kAuto);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_RESET,     0, (uint)kReset);
        }
    }

    private void UnregisterAllHotkeys()
    {
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_TOGGLE_GUI);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_EMERGENCY);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_AUTOCALIB);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_RESET);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_STARTSTOP);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_STARTSTOP_ALT);
    }

    private void HideAppWindow()
    {
        if (Visible)
        {
            Hide();
            // Disattiva F1 e F2 mentre l'app è nascosta, lasciando attivi solo Mostra (N) e Avvia (\)
            RegisterAllHotkeys();
        }
    }

    private void ShowAppWindow()
    {
        if (!Visible)
        {
            Show();
            BringToFront();
            // Riattiva F1 e F2 quando l'app torna visibile
            RegisterAllHotkeys();
        }
    }

    private void ToggleGuiVisibility()
    {
        if (_recordingButton != null)
            return;

        if (Visible)
            HideAppWindow();
        else
            ShowAppWindow();
    }

    private void SaveAndApplyHotkeys()
    {
        SyncConfigFromUi();
        _config.SaveAll();
        RegisterAllHotkeys();
        UpdateFooterStatusText();
        SystemSounds.Beep.Play();
        SwitchView(showBot: true);
    }

    private void ResetCalibration()
    {
        // Consentito solo quando la finestra è visibile e il bot è fermo
        if (_bot.IsRunning || !Visible)
            return;

        _currentAnalysis = null;
        _lblStatusDot.ForeColor = ColAmber;
        _lblCalibStatus.Text = "Calibrazione resettata";
        _lblCoords.Text = $"Premi {_config.HK_Auto} o Avvia per ricalibrare";
        SystemSounds.Beep.Play();
    }

    private bool RunAutoCalibrate(bool hideWindow)
    {
        if (_bot.IsRunning)
            return false;

        SyncConfigFromUi();
        if (!AppConfig.TryParseGrid(_config.Grid, out int cols, out int rows))
        {
            SystemSounds.Hand.Play();
            _lblStatusDot.ForeColor = Color.FromArgb(239, 68, 68);
            _lblCalibStatus.Text = "Formato Griglia non valido (es. 100x100)";
            ShowAppWindow();
            return false;
        }

        if (hideWindow && Visible)
        {
            HideAppWindow();
        }

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SystemSounds.Hand.Play();
            _lblStatusDot.ForeColor = Color.FromArgb(239, 68, 68);
            _lblCalibStatus.Text = "Finestra Coloring Pixels non trovata!";
            ShowAppWindow();
            return false;
        }

        _lastGameHwnd = gameHwnd;
        NativeMethods.SetForegroundWindow(gameHwnd);
        System.Threading.Thread.Sleep(90);

        if (!VisionEngine.TryAnalyzeCanvas(gameHwnd, cols, rows, out CanvasAnalysisResult? res, out string err) || res == null)
        {
            SystemSounds.Hand.Play();
            _lblStatusDot.ForeColor = Color.FromArgb(239, 68, 68);
            _lblCalibStatus.Text = err;
            ShowAppWindow();
            return false;
        }

        _currentAnalysis = res;
        int totalCells = cols * rows;
        int pctShape = (int)Math.Round(100.0 * res.TotalDrawableCells / Math.Max(1, totalCells));

        _lblStatusDot.ForeColor = ColEmerald;
        _lblCalibStatus.Text = $"Calibrato: {res.CanvasScreenBounds.Width}×{res.CanvasScreenBounds.Height}px ({pctShape}% attivo)";
        _lblCoords.Text = $"[{res.FirstCellCenter.X},{res.FirstCellCenter.Y}] → [{res.LastCellCenter.X},{res.LastCellCenter.Y}]";

        Console.Beep(1200, 90);
        Console.Beep(1600, 140);
        return true;
    }

    private void ToggleStartStop()
    {
        if (_recordingButton != null)
            return;

        if (_bot.IsRunning)
        {
            _bot.Stop();
            SetProgressPercent(0);
            _lblProgress.Text = $"🛑 Fermato (Premi {_config.HK_ToggleGui} per il pannello)";
            Console.Beep(400, 140);
            return;
        }

        SyncConfigFromUi();
        if (!int.TryParse(_config.Colors, out int numColors) || numColors < 1)
        {
            SystemSounds.Hand.Play();
            _lblProgress.Text = "❌ Inserisci un N. Colori valido (>= 1)";
            ShowAppWindow();
            return;
        }

        _config.SaveSettingsOnly();

        if (Visible)
        {
            HideAppWindow();
        }

        // Se era già stato autocalibrato prima che la finestra si nascondesse, usa la calibrazione pronta;
        // altrimenti esegue l'autocalibrazione automatica prima di partire.
        if (_currentAnalysis == null)
        {
            if (!RunAutoCalibrate(hideWindow: true) || _currentAnalysis == null)
                return;
        }

        Keys startKey = AppConfig.ParseKey(_config.HK_Start, Keys.Oem5);
        _bot.Start(_currentAnalysis, _lastGameHwnd, numColors, _config.Speed, _config.ColorSwitch, startKey);
    }

    private void OnBotProgressChanged(int currentColor, int totalColors, string statusText)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnBotProgressChanged(currentColor, totalColors, statusText)));
            return;
        }

        int pct = (int)Math.Round(((double)(currentColor - 1) / Math.Max(1, totalColors)) * 100.0);
        SetProgressPercent(pct);
        _lblProgress.Text = statusText;
    }

    private void OnBotFinished(string message, bool completed)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnBotFinished(message, completed)));
            return;
        }

        SetProgressPercent(completed ? 100 : 0);
        _lblProgress.Text = completed
            ? $"✅ Completato! ({_config.HK_ToggleGui} per il pannello)"
            : message;
        if (completed)
            Console.Beep(1500, 260);
        else
            Console.Beep(350, 200);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            switch (id)
            {
                case HOTKEY_ID_TOGGLE_GUI:
                    ToggleGuiVisibility();
                    return;
                case HOTKEY_ID_EMERGENCY:
                    if (_bot.IsRunning)
                    {
                        _bot.Stop();
                        SetProgressPercent(0);
                        _lblProgress.Text = "🛑 Stop di emergenza (ESC)";
                    }
                    return;
                case HOTKEY_ID_STARTSTOP:
                case HOTKEY_ID_STARTSTOP_ALT:
                    ToggleStartStop();
                    return;
                case HOTKEY_ID_AUTOCALIB:
                    // Consentito SOLO quando l'app non è nascosta
                    if (Visible)
                        RunAutoCalibrate(hideWindow: true);
                    return;
                case HOTKEY_ID_RESET:
                    // Consentito SOLO quando l'app non è nascosta
                    if (Visible)
                        ResetCalibration();
                    return;
            }
        }
        base.WndProc(ref m);
    }
}
