using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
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
    private static readonly Color ColEmeraldBg  = Color.FromArgb(18, 65, 52);
    private static readonly Color ColAmber      = Color.FromArgb(245, 158, 11);

    private readonly AppConfig _config = new();
    private readonly BotEngine _bot = new();

    private LiveGameState? _lastState;
    private IntPtr _lastGameHwnd = IntPtr.Zero;

    // Hook tastiera globale WH_KEYBOARD_LL (funziona sempre anche da finestra nascosta e sopra giochi fullscreen)
    private IntPtr _keyboardHookId = IntPtr.Zero;
    private NativeMethods.LowLevelKeyboardProc? _keyboardProc;
    private volatile bool _isWindowVisible = true;
    private volatile bool _isRecordingKey;
    private volatile bool _isClosing;
    private long _lastHotkeyTick;

    // Cached virtual keys per il callback ultra-rapido
    private volatile int _vkStart  = (int)Keys.Oem5;
    private volatile int _vkToggle = (int)Keys.N;
    private volatile int _vkAuto   = (int)Keys.F1;
    private volatile int _vkReset  = (int)Keys.F2;

    // System Tray Icon & Single-Instance Wakeup Event (riapre l'app cliccando sull'icona!)
    private NotifyIcon? _trayIcon;
    private EventWaitHandle? _showWindowEvent;
    private Thread? _wakeupThread;

    // Stato delle 2 Mod In-Game (senza dnSpy e senza mai chiudere il gioco)
    private bool _modNoErrorsEnabled;
    private bool _modHighlighterEnabled;
    private bool _hookReady;
    private readonly System.Windows.Forms.Timer _liveSyncTimer = new();

    // Navigazione Pill
    private readonly Button _pillBot  = new();
    private readonly Button _pillKeys = new();
    private readonly Panel _viewBot   = new();
    private readonly Panel _viewKeys  = new();

    // Telemetria Live 100% Automatica (sola lettura — niente input manuali!)
    private readonly Label _lblGridVal   = new();
    private readonly Label _lblColorsVal = new();
    private readonly Label _lblPixelVal  = new();

    // Controlli Vista Mod Menu
    private DarkDropdown _ddSpeed = null!;
    private Button _btnAutoCalib = null!;
    private Button _btnReset = null!;
    private Button _btnModNoErrors = null!;
    private Button _btnModHighlighter = null!;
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
        ClientSize = new Size(276, 404);
        BackColor = ColBg;
        ForeColor = ColTextMain;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "PixelBot.ico");
        if (File.Exists(iconPath))
        {
            try { Icon = new Icon(iconPath); } catch { }
        }
        if (Icon == null && !string.IsNullOrEmpty(Environment.ProcessPath))
        {
            try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }
        }

        Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(Math.Max(20, workingArea.Right - Width - 20), 24);

        string? managedDir = GameModPatcher.FindManagedDirectory();
        GameModPatcher.GetCurrentModStates(managedDir, out _modNoErrorsEnabled, out _modHighlighterEnabled);
        _hookReady = GameModPatcher.EnsureHookPreinstalledSilently(out _);

        BuildMinimalUi();
        SetupTrayIcon();
        StartSingleInstanceWakeupListener();
        UpdateModButtonsVisuals();
        RefreshLiveTelemetryUi(requestFresh: false);

        _liveSyncTimer.Interval = 600;
        _liveSyncTimer.Tick += (_, _) => OnLiveSyncTick();
        _liveSyncTimer.Start();

        _bot.ProgressChanged += OnBotProgressChanged;
        _bot.Finished += OnBotFinished;

        HandleCreated += (_, _) => NativeMethods.EnableRoundedCorners(Handle);
        Shown += (_, _) =>
        {
            _isWindowVisible = true;
            InstallGlobalKeyboardHook();
        };
        KeyDown += OnFormKeyDown;
        FormClosing += (_, _) =>
        {
            _isClosing = true;
            _liveSyncTimer.Stop();
            _bot.Stop();
            UninstallGlobalKeyboardHook();
            try { _showWindowEvent?.Set(); } catch { }
            try { _showWindowEvent?.Dispose(); } catch { }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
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

        // ── PILL SWITCHER (Mod Menu | Scorciatoie) ────────────────────────────
        var pillContainer = new Panel
        {
            Location = new Point(14, 41),
            Size = new Size(Width - 28, 30),
            BackColor = ColCard
        };

        ConfigurePillButton(_pillBot, "✦  Mod Menu", new Point(3, 3), new Size(120, 24), active: true);
        _pillBot.Click += (_, _) => SwitchView(showBot: true);

        ConfigurePillButton(_pillKeys, "⌨  Scorciatoie", new Point(125, 3), new Size(120, 24), active: false);
        _pillKeys.Click += (_, _) => SwitchView(showBot: false);

        pillContainer.Controls.Add(_pillBot);
        pillContainer.Controls.Add(_pillKeys);
        Controls.Add(pillContainer);

        // ── VISTA 1: TELEMETRIA AUTO, SNIPER MIRATO & MOD MENU ────────────────
        _viewBot.Location = new Point(14, 78);
        _viewBot.Size = new Size(Width - 28, 280);
        _viewBot.BackColor = ColBg;

        // Riga 1: 3 Badge Telemetria Sola Lettura (Griglia, Colori, Dim. Pixel Quadrato)
        _viewBot.Controls.Add(CreateTelemetryTile("GRIGLIA", _lblGridVal, "—", new Point(0, 0), new Size(78, 42)));
        _viewBot.Controls.Add(CreateTelemetryTile("COLORI", _lblColorsVal, "—", new Point(85, 0), new Size(78, 42)));
        _viewBot.Controls.Add(CreateTelemetryTile("PIXEL", _lblPixelVal, "—", new Point(170, 0), new Size(78, 42)));

        // Riga 2: Velocità (full width — cambio colore sempre automatico)
        _viewBot.Controls.Add(CreateMutedLabel("VELOCITÀ", new Point(2, 50), new Size(244, 14)));

        _ddSpeed = new DarkDropdown(new[]
        {
            "0.50x", "0.75x", "1.0x", "1.25x", "1.50x", "2.0x", "3.0x"
        }, _config.Speed)
        {
            Location = new Point(0, 66),
            Size = new Size(248, 28)
        };
        _viewBot.Controls.Add(_ddSpeed);

        // Card Stato Calibrazione + Pulsanti Rapidi
        var statusCard = new Panel
        {
            Location = new Point(0, 102),
            Size = new Size(248, 66),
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
        _lblStatusDot.Location = new Point(8, 6);
        _lblStatusDot.Size = new Size(16, 16);
        statusCard.Controls.Add(_lblStatusDot);

        _lblCalibStatus.Text = "In attesa di un disegno...";
        _lblCalibStatus.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        _lblCalibStatus.ForeColor = ColTextMain;
        _lblCalibStatus.Location = new Point(25, 6);
        _lblCalibStatus.Size = new Size(216, 16);
        statusCard.Controls.Add(_lblCalibStatus);

        _lblCoords.Text = "Pronto";
        _lblCoords.Font = new Font("Segoe UI", 7.4f);
        _lblCoords.ForeColor = ColTextMuted;
        _lblCoords.Location = new Point(25, 22);
        _lblCoords.Size = new Size(216, 14);
        statusCard.Controls.Add(_lblCoords);

        _btnAutoCalib = CreateFlatButton("✦  AutoCalibra", new Point(8, 39), new Size(150, 22), ColSecondary, ColBorder);
        _btnAutoCalib.Font = new Font("Segoe UI", 7.75f, FontStyle.Bold);
        _btnAutoCalib.Click += (_, _) => RunAutoCalibrate(hideWindow: true);
        statusCard.Controls.Add(_btnAutoCalib);

        _btnReset = CreateFlatButton("↺  Reset", new Point(164, 39), new Size(76, 22), ColSecondary, ColBorder);
        _btnReset.Font = new Font("Segoe UI", 7.75f, FontStyle.Bold);
        _btnReset.Click += (_, _) => ResetCalibration();
        statusCard.Controls.Add(_btnReset);

        _viewBot.Controls.Add(statusCard);

        // ── SEZIONE MOD IN-GAME ───────────────────────────────────────────────
        _viewBot.Controls.Add(CreateMutedLabel("MOD IN-GAME", new Point(2, 175), new Size(244, 14)));

        _btnModNoErrors = CreateFlatButton("○ No-Errori: OFF", new Point(0, 192), new Size(120, 28), ColInput, ColSecondary);
        _btnModNoErrors.Font = new Font("Segoe UI", 7.6f, FontStyle.Bold);
        _btnModNoErrors.FlatAppearance.BorderSize = 1;
        _btnModNoErrors.FlatAppearance.BorderColor = ColBorder;
        _btnModNoErrors.Click += (_, _) => ToggleModNoErrors();
        _viewBot.Controls.Add(_btnModNoErrors);

        _btnModHighlighter = CreateFlatButton("○ Evidenzia: OFF", new Point(128, 192), new Size(120, 28), ColInput, ColSecondary);
        _btnModHighlighter.Font = new Font("Segoe UI", 7.6f, FontStyle.Bold);
        _btnModHighlighter.FlatAppearance.BorderSize = 1;
        _btnModHighlighter.FlatAppearance.BorderColor = ColBorder;
        _btnModHighlighter.Click += (_, _) => ToggleModHighlighter();
        _viewBot.Controls.Add(_btnModHighlighter);

        // Pulsante Primario AVVIA
        var btnStart = CreateFlatButton("▶   AVVIA", new Point(0, 232), new Size(248, 38), ColAccent, ColAccentHov);
        btnStart.Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
        btnStart.Click += (_, _) => ToggleStartStop();
        _viewBot.Controls.Add(btnStart);

        Controls.Add(_viewBot);

        // ── VISTA 2: SCORCIATOIE ──────────────────────────────────────────────
        _viewKeys.Location = new Point(14, 78);
        _viewKeys.Size = new Size(Width - 28, 280);
        _viewKeys.BackColor = ColBg;
        _viewKeys.Visible = false;

        _viewKeys.Controls.Add(CreateMutedLabel("SCORCIATOIE", new Point(2, 0), new Size(244, 14)));

        AddKeyRecorderRow(_viewKeys, "AutoCalibra",       _btnKeyAuto,   _config.HK_Auto,      y: 24);
        AddKeyRecorderRow(_viewKeys, "Reset",             _btnKeyReset,  _config.HK_Reset,     y: 62);
        AddKeyRecorderRow(_viewKeys, "Avvia / Ferma",     _btnKeyStart,  _config.HK_Start,     y: 100);
        AddKeyRecorderRow(_viewKeys, "Mostra / Nascondi", _btnKeyToggle, _config.HK_ToggleGui, y: 138);

        var btnSaveKeys = CreateFlatButton("✓   SALVA", new Point(0, 186), new Size(248, 36), ColAccent, ColAccentHov);
        btnSaveKeys.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        btnSaveKeys.Click += (_, _) => SaveAndApplyHotkeys();
        _viewKeys.Controls.Add(btnSaveKeys);

        Controls.Add(_viewKeys);

        // ── FOOTER: PROGRESS BAR SLIM & STATUS ────────────────────────────────
        _progressTrack.Location = new Point(14, 366);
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
        _lblProgress.Location = new Point(14, 376);
        _lblProgress.Size = new Size(248, 16);
        Controls.Add(_lblProgress);
    }

    private static Panel CreateTelemetryTile(string caption, Label valLabel, string initialVal, Point loc, Size size)
    {
        var tile = new Panel
        {
            Location = loc,
            Size = size,
            BackColor = ColCard
        };
        tile.Paint += (_, e) =>
        {
            using var pen = new Pen(ColBorder, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, tile.Width - 1, tile.Height - 1);
        };

        var lblCap = new Label
        {
            Text = caption,
            Font = new Font("Segoe UI", 6.75f, FontStyle.Bold),
            ForeColor = ColTextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(2, 4),
            Size = new Size(size.Width - 4, 13)
        };
        tile.Controls.Add(lblCap);

        valLabel.Text = initialVal;
        valLabel.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        valLabel.ForeColor = ColTextMain;
        valLabel.TextAlign = ContentAlignment.MiddleCenter;
        valLabel.Location = new Point(2, 18);
        valLabel.Size = new Size(size.Width - 4, 19);
        tile.Controls.Add(valLabel);

        return tile;
    }

    private void OnLiveSyncTick()
    {
        if (_bot.IsRunning)
            return;

        if (!_hookReady)
        {
            _hookReady = GameModPatcher.EnsureHookPreinstalledSilently(out string hookStatus);
            if (_hookReady && !string.IsNullOrEmpty(hookStatus))
            {
                _lblProgress.Text = hookStatus;
            }
        }

        RefreshLiveTelemetryUi(requestFresh: false);
    }

    private bool RefreshLiveTelemetryUi(bool requestFresh)
    {
        LiveGameState? state;
        bool ok = requestFresh
            ? GameModPatcher.RequestAndReadLiveState(out state, timeoutMs: 200)
            : GameModPatcher.TryReadLiveGameState(out state);

        if (!ok || state == null)
            return false;

        _lastState = state;
        _lblGridVal.Text   = $"{state.Cols}×{state.Rows}";
        _lblColorsVal.Text = $"{state.RemainingColors}/{state.TotalColors}";

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd != IntPtr.Zero && NativeMethods.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
        {
            _lastGameHwnd = gameHwnd;
            double pw = state.GetPixelSquareWidth(clientRect);
            double ph = state.GetPixelSquareHeight(clientRect);
            _lblPixelVal.Text = $"{pw.ToString("0.0", CultureInfo.InvariantCulture)}px";

            _lblStatusDot.ForeColor = ColEmerald;
            _lblCalibStatus.Text = state.SelectedColorId > 0
                ? $"Colore #{state.SelectedColorId} • {state.TargetCells.Count} pixel"
                : $"Livello {state.Cols}×{state.Rows}";
            _lblCoords.Text = $"Pixel: {pw.ToString("0.0", CultureInfo.InvariantCulture)}×{ph.ToString("0.0", CultureInfo.InvariantCulture)} px";
        }
        else
        {
            _lblPixelVal.Text = "auto";
            _lblStatusDot.ForeColor = ColEmerald;
            _lblCalibStatus.Text = $"Livello {state.Cols}×{state.Rows}";
            _lblCoords.Text = $"Colori rimasti: {state.RemainingColors}/{state.TotalColors}";
        }

        return true;
    }

    private void UpdateModButtonsVisuals()
    {
        if (_btnModNoErrors != null)
        {
            _btnModNoErrors.Text = _modNoErrorsEnabled ? "● No-Errori: ON" : "○ No-Errori: OFF";
            _btnModNoErrors.BackColor = _modNoErrorsEnabled ? ColEmeraldBg : ColInput;
            _btnModNoErrors.ForeColor = _modNoErrorsEnabled ? ColEmerald : ColTextMuted;
            _btnModNoErrors.FlatAppearance.BorderColor = _modNoErrorsEnabled ? ColEmerald : ColBorder;
        }

        if (_btnModHighlighter != null)
        {
            _btnModHighlighter.Text = _modHighlighterEnabled ? "● Evidenzia: ON" : "○ Evidenzia: OFF";
            _btnModHighlighter.BackColor = _modHighlighterEnabled ? ColEmeraldBg : ColInput;
            _btnModHighlighter.ForeColor = _modHighlighterEnabled ? ColEmerald : ColTextMuted;
            _btnModHighlighter.FlatAppearance.BorderColor = _modHighlighterEnabled ? ColEmerald : ColBorder;
        }
    }

    private void ToggleModNoErrors()
    {
        _modNoErrorsEnabled = !_modNoErrorsEnabled;
        ApplyInGameMods();
    }

    private void ToggleModHighlighter()
    {
        _modHighlighterEnabled = !_modHighlighterEnabled;
        ApplyInGameMods();
    }

    private void ApplyInGameMods()
    {
        UpdateModButtonsVisuals();
        if (GameModPatcher.SetModStates(_modNoErrorsEnabled, _modHighlighterEnabled, out string msg))
        {
            SoftSound.PlayClick();
            _lblProgress.Text = msg;
        }
        else
        {
            SoftSound.PlayStop();
            _lblProgress.Text = msg;
        }
    }

    private void UpdateFooterStatusText()
    {
        _lblProgress.Text = $"{_config.HK_Start} Avvia  •  {_config.HK_ToggleGui} Nascondi  •  ESC Stop";
    }

    private void SwitchView(bool showBot)
    {
        _recordingButton = null;
        _isRecordingKey = false;
        _viewBot.Visible = showBot;
        _viewKeys.Visible = !showBot;
        ConfigurePillButton(_pillBot,  "✦  Mod Menu",    _pillBot.Location,  _pillBot.Size,  active: showBot);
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
            _isRecordingKey = true;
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
        _isRecordingKey = false;
    }

    private void SetProgressPercent(int pct)
    {
        int clamped = Math.Clamp(pct, 0, 100);
        _progressFill.Width = (int)Math.Round((_progressTrack.Width * clamped) / 100.0);
    }

    private void SyncConfigFromUi()
    {
        _config.Speed = string.IsNullOrEmpty(_ddSpeed.SelectedItem) ? "1.0x" : _ddSpeed.SelectedItem;

        if (!string.IsNullOrWhiteSpace(_btnKeyAuto.Text) && !_btnKeyAuto.Text.StartsWith("Premi"))
            _config.HK_Auto = _btnKeyAuto.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyReset.Text) && !_btnKeyReset.Text.StartsWith("Premi"))
            _config.HK_Reset = _btnKeyReset.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyStart.Text) && !_btnKeyStart.Text.StartsWith("Premi"))
            _config.HK_Start = _btnKeyStart.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyToggle.Text) && !_btnKeyToggle.Text.StartsWith("Premi"))
            _config.HK_ToggleGui = _btnKeyToggle.Text.Trim().ToUpperInvariant();
    }

    private void SetupTrayIcon()
    {
        var trayMenu = new ContextMenuStrip();
        var itemToggle = new ToolStripMenuItem("Mostra / Nascondi");
        itemToggle.Click += (_, _) => ToggleGuiVisibility();

        var itemStart = new ToolStripMenuItem("Avvia / Ferma");
        itemStart.Click += (_, _) => ToggleStartStop();

        var itemExit = new ToolStripMenuItem("Esci");
        itemExit.Click += (_, _) => Close();

        trayMenu.Items.Add(itemToggle);
        trayMenu.Items.Add(itemStart);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(itemExit);

        _trayIcon = new NotifyIcon
        {
            Icon = Icon ?? SystemIcons.Application,
            Text = AppConfig.AppTitle,
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ShowAppWindow();
        };
        _trayIcon.DoubleClick += (_, _) => ShowAppWindow();
    }

    private void StartSingleInstanceWakeupListener()
    {
        try
        {
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowWindowEventName);
            _wakeupThread = new Thread(() =>
            {
                while (!_isClosing)
                {
                    try
                    {
                        if (_showWindowEvent != null && _showWindowEvent.WaitOne())
                        {
                            if (_isClosing) break;
                            if (IsHandleCreated && !IsDisposed)
                                BeginInvoke(new Action(ShowAppWindow));
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            })
            {
                IsBackground = true
            };
            _wakeupThread.Start();
        }
        catch { }
    }

    private void UpdateCachedVirtualKeys()
    {
        _vkStart  = (int)AppConfig.ParseKey(_config.HK_Start,     Keys.Oem5);
        _vkToggle = (int)AppConfig.ParseKey(_config.HK_ToggleGui, Keys.N);
        _vkAuto   = (int)AppConfig.ParseKey(_config.HK_Auto,      Keys.F1);
        _vkReset  = (int)AppConfig.ParseKey(_config.HK_Reset,     Keys.F2);
    }

    private void InstallGlobalKeyboardHook()
    {
        UpdateCachedVirtualKeys();
        if (_keyboardHookId != IntPtr.Zero)
            return;

        _keyboardProc = KeyboardHookCallback;
        using Process curProc = Process.GetCurrentProcess();
        using ProcessModule? curMod = curProc.MainModule;
        IntPtr hMod = NativeMethods.GetModuleHandle(curMod?.ModuleName);
        _keyboardHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
        if (_keyboardHookId == IntPtr.Zero)
            _keyboardHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, IntPtr.Zero, 0);
    }

    private void UninstallGlobalKeyboardHook()
    {
        if (_keyboardHookId != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }
    }

    private static bool IsTypingKey(int vk)
    {
        // Lettere A-Z, cifre 0-9, barra spaziatrice e punteggiatura OEM
        if (vk >= (int)Keys.A && vk <= (int)Keys.Z) return true;
        if (vk >= (int)Keys.D0 && vk <= (int)Keys.D9) return true;
        if (vk >= (int)Keys.NumPad0 && vk <= (int)Keys.NumPad9) return true;
        if (vk == (int)Keys.Space) return true;
        if ((vk >= 0xBA && vk <= 0xDF) || vk == 0xE2) return true;
        return false;
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_isRecordingKey && !_isClosing && IsHandleCreated && !IsDisposed &&
            (wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN))
        {
            // Non interferire mai con scorciatoie di sistema (Ctrl+N, Alt+F4, ecc.)
            if (NativeMethods.IsKeyDown(Keys.ControlKey) || NativeMethods.IsKeyDown(Keys.Menu))
                return NativeMethods.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);

            int vk = Marshal.ReadInt32(lParam);
            long now = Environment.TickCount64;

            bool isEsc    = (vk == (int)Keys.Escape);
            bool isToggle = (vk == _vkToggle);
            bool isStart  = (vk == _vkStart) || (_vkStart == (int)Keys.Oem5 && vk == (int)Keys.OemBackslash);
            bool isAuto   = (vk == _vkAuto);
            bool isReset  = (vk == _vkReset);

            if (isEsc && _bot.IsRunning)
            {
                BeginInvoke(new Action(() =>
                {
                    _bot.Stop();
                    SetProgressPercent(0);
                    _lblProgress.Text = "🛑 Stop di emergenza (ESC)";
                    SoftSound.PlayStop();
                    ShowAppWindow();
                }));
                return (IntPtr)1;
            }

            if (isToggle || isStart || isAuto || isReset)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                bool isGameOrBot = (fg == Handle) || NativeMethods.IsColoringPixelsWindow(fg, _lastGameHwnd);

                // Toggle (N): attivo su Coloring Pixels / PixelBot (oppure ovunque se è un tasto non-testuale come F4-F12)
                if (isToggle && (isGameOrBot || !IsTypingKey(_vkToggle)))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(ToggleGuiVisibility));
                    }
                    // Consuma il tasto per evitare che scriva "n" o rinomini file/icone
                    return (IntPtr)1;
                }

                // Avvia/Ferma (\): attivo se il bot sta girando oppure su Coloring Pixels / PixelBot
                if (isStart && (_bot.IsRunning || isGameOrBot))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(ToggleStartStop));
                    }
                    return (IntPtr)1;
                }

                // F1 (AutoCalibra) e F2 (Reset): attivi SOLO a finestra visibile E su gioco/PixelBot (mai su Desktop/Esplora File)
                if (_isWindowVisible && isGameOrBot && isAuto)
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(() => RunAutoCalibrate(hideWindow: true)));
                    }
                    return (IntPtr)1;
                }

                if (_isWindowVisible && isGameOrBot && isReset)
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(ResetCalibration));
                    }
                    return (IntPtr)1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private void HideAppWindow()
    {
        if (Visible)
        {
            _isWindowVisible = false;
            Hide();
        }
    }

    private void ShowAppWindow()
    {
        _isWindowVisible = true;
        if (!Visible)
            Show();

        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        NativeMethods.ShowWindow(Handle, NativeMethods.SW_RESTORE);
        TopMost = false;
        TopMost = true;
        Activate();
        BringToFront();
        NativeMethods.SetForegroundWindow(Handle);
        RefreshLiveTelemetryUi(requestFresh: false);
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
        UpdateCachedVirtualKeys();
        UpdateFooterStatusText();
        SoftSound.PlayClick();
        SwitchView(showBot: true);
    }

    private void ResetCalibration()
    {
        if (_bot.IsRunning || !Visible)
            return;

        _lastState = null;
        _lblGridVal.Text   = "—";
        _lblColorsVal.Text = "—";
        _lblPixelVal.Text  = "—";
        _lblStatusDot.ForeColor = ColAmber;
        _lblCalibStatus.Text = "Calibrazione resettata";
        _lblCoords.Text = "Pronto";
        SoftSound.PlayClick();
    }

    private bool RunAutoCalibrate(bool hideWindow)
    {
        if (_bot.IsRunning)
            return false;

        SyncConfigFromUi();

        if (hideWindow && Visible)
        {
            HideAppWindow();
        }

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SoftSound.PlayStop();
            _lblStatusDot.ForeColor = Color.FromArgb(239, 68, 68);
            _lblCalibStatus.Text = "Finestra Coloring Pixels non trovata!";
            ShowAppWindow();
            return false;
        }

        _lastGameHwnd = gameHwnd;
        NativeMethods.SetForegroundWindow(gameHwnd);
        System.Threading.Thread.Sleep(70);

        if (!RefreshLiveTelemetryUi(requestFresh: true) || _lastState == null)
        {
            SoftSound.PlayStop();
            _lblStatusDot.ForeColor = Color.FromArgb(239, 68, 68);
            _lblCalibStatus.Text = "Apri un disegno nel gioco prima di calibrare";
            ShowAppWindow();
            return false;
        }

        SoftSound.PlayReady();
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
            _lblProgress.Text = "🛑 Fermato";
            SoftSound.PlayStop();
            ShowAppWindow();
            return;
        }

        SyncConfigFromUi();
        _config.SaveSettingsOnly();

        if (Visible)
        {
            HideAppWindow();
        }

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SoftSound.PlayStop();
            _lblProgress.Text = "❌ Apri Coloring Pixels prima di avviare!";
            ShowAppWindow();
            return;
        }

        _lastGameHwnd = gameHwnd;
        _bot.StartTargeted(_lastGameHwnd, _config.Speed);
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
            ? $"✅ Disegno completato al 100%!"
            : message;
        if (completed)
            SoftSound.PlayComplete();
        else
            SoftSound.PlayStop();

        // Riapre automaticamente il pannello a fine lavoro o in caso di errore così è subito pronto
        ShowAppWindow();
    }
}
