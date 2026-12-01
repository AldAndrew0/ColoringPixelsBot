using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PixelBot;

internal sealed class MainForm : Form
{
    private const int CS_DROPSHADOW = 0x00020000;

    private readonly AppConfig _config = new();
    private readonly BotEngine _bot = new();

    private LiveGameState? _lastState;
    private IntPtr _lastGameHwnd = IntPtr.Zero;

    // Hook tastiera globale WH_KEYBOARD_LL contesto-sicuro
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

    // System Tray Icon & Single-Instance Wakeup Event
    private NotifyIcon? _trayIcon;
    private EventWaitHandle? _showWindowEvent;
    private Thread? _wakeupThread;

    // Stato delle 2 Mod In-Game (live, senza mai chiudere il gioco)
    private bool _modNoErrorsEnabled;
    private bool _modHighlighterEnabled;
    private bool _hookReady;
    private readonly System.Windows.Forms.Timer _liveSyncTimer = new();

    // Navigazione Tab Mod Menu
    private ModTabButton _tabMod  = null!;
    private ModTabButton _tabKeys = null!;
    private readonly Panel _viewBot  = new();
    private readonly Panel _viewKeys = new();

    // Telemetria Live 100% Automatica (sola lettura)
    private readonly Label _lblGridVal   = new();
    private readonly Label _lblColorsVal = new();
    private readonly Label _lblPixelVal  = new();

    // Controlli Vista Mod Menu
    private ModToggleRow _rowModNoErrors    = null!;
    private ModToggleRow _rowModHighlighter = null!;
    private DarkDropdown _ddSpeed           = null!;
    private ModButton _btnAutoCalib         = null!;
    private ModButton _btnReset             = null!;
    private ModButton _btnStart             = null!;
    private readonly Label _lblStatusDot    = new();
    private readonly Label _lblCalibStatus  = new();
    private readonly ModProgressBar _progressBar = new();
    private readonly Label _lblProgress     = new();

    // Controlli Vista Tasti
    private ModButton _btnKeyAuto   = null!;
    private ModButton _btnKeyReset  = null!;
    private ModButton _btnKeyStart  = null!;
    private ModButton _btnKeyToggle = null!;
    private ModButton? _recordingButton;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ClassStyle |= CS_DROPSHADOW;
            return cp;
        }
    }

    public MainForm()
    {
        Text = AppConfig.AppTitle;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Opacity = 0.94; // Leggera trasparenza stile Mod Menu (senza esagerare)
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(276, 442);
        BackColor = ModTheme.Base;
        ForeColor = ModTheme.Text;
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

        BuildModMenuUi();
        SetupTrayIcon();
        StartSingleInstanceWakeupListener();
        UpdateModTogglesVisuals();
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
        using var pen = new Pen(ModTheme.Hairline, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    private void BuildModMenuUi()
    {
        // ── 1. HEADER BAR DRAGGABILE ──────────────────────────────────────────
        var header = new Panel
        {
            Location = new Point(1, 1),
            Size = new Size(Width - 2, 40),
            BackColor = ModTheme.Base,
            Cursor = Cursors.SizeAll
        };
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var picIcon = new PictureBox
        {
            Location = new Point(14, 11),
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
            Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
            ForeColor = ModTheme.Text,
            Location = new Point(38, 10),
            Size = new Size(64, 20),
            Cursor = Cursors.SizeAll
        };
        lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Controls.Add(lblTitle);

        var lblBadge = new Label
        {
            Text = "v" + AppConfig.AppVersion,
            Font = new Font("Segoe UI", 7.25f, FontStyle.Bold),
            ForeColor = ModTheme.Accent,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(104, 11),
            Size = new Size(46, 17),
            Cursor = Cursors.SizeAll
        };
        lblBadge.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) NativeMethods.DragWindow(Handle); };
        header.Controls.Add(lblBadge);

        var btnHide = CreateHeaderIconButton("—", new Point(Width - 62, 8));
        btnHide.Click += (_, _) => HideAppWindow();
        header.Controls.Add(btnHide);

        var btnClose = CreateHeaderIconButton("✕", new Point(Width - 34, 8));
        btnClose.Click += (_, _) => Close();
        header.Controls.Add(btnClose);

        Controls.Add(header);

        // ── 2. MOD MENU TAB BAR (UNDERLINE STYLE) ─────────────────────────────
        var tabBar = new Panel
        {
            Location = new Point(1, 41),
            Size = new Size(Width - 2, 32),
            BackColor = ModTheme.Base
        };
        tabBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 0, tabBar.Height - 1, tabBar.Width, tabBar.Height - 1);
        };

        int halfW = (Width - 2) / 2;
        _tabMod = new ModTabButton("Mod Menu", active: true)
        {
            Location = new Point(0, 0),
            Size = new Size(halfW, 31)
        };
        _tabMod.Click += (_, _) => SwitchView(showBot: true);

        _tabKeys = new ModTabButton("Tasti", active: false)
        {
            Location = new Point(halfW, 0),
            Size = new Size(Width - 2 - halfW, 31)
        };
        _tabKeys.Click += (_, _) => SwitchView(showBot: false);

        tabBar.Controls.Add(_tabMod);
        tabBar.Controls.Add(_tabKeys);
        Controls.Add(tabBar);

        // ── 3. VISTA 1: MOD MENU ──────────────────────────────────────────────
        _viewBot.Location = new Point(16, 83);
        _viewBot.Size = new Size(244, 318);
        _viewBot.BackColor = ModTheme.Base;

        // A. Barra Telemetria Unificata (GRIGLIA | COLORI | PIXEL)
        var telemetryBar = new ModCardPanel
        {
            Location = new Point(0, 0),
            Size = new Size(244, 46)
        };
        telemetryBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 81, 10, 81, 36);
            e.Graphics.DrawLine(pen, 163, 10, 163, 36);
        };

        AddTelemetryColumn(telemetryBar, "GRIGLIA", _lblGridVal,   x: 2,   w: 78);
        AddTelemetryColumn(telemetryBar, "COLORI",  _lblColorsVal, x: 83,  w: 78);
        AddTelemetryColumn(telemetryBar, "PIXEL",   _lblPixelVal,  x: 165, w: 77);
        _viewBot.Controls.Add(telemetryBar);

        // B. Sezione MOD IN-GAME (2 righe con Pill Toggle Switch)
        _viewBot.Controls.Add(CreateSectionHeader("MOD IN-GAME", new Point(2, 56)));

        var modCard = new ModCardPanel
        {
            Location = new Point(0, 73),
            Size = new Size(244, 74)
        };

        _rowModNoErrors = new ModToggleRow("No-Errori")
        {
            Location = new Point(2, 2),
            Size = new Size(240, 35),
            ShowBottomDivider = true
        };
        _rowModNoErrors.Click += (_, _) => ToggleModNoErrors();
        modCard.Controls.Add(_rowModNoErrors);

        _rowModHighlighter = new ModToggleRow("Evidenziatore")
        {
            Location = new Point(2, 37),
            Size = new Size(240, 35),
            ShowBottomDivider = false
        };
        _rowModHighlighter.Click += (_, _) => ToggleModHighlighter();
        modCard.Controls.Add(_rowModHighlighter);

        _viewBot.Controls.Add(modCard);

        // C. Sezione BOT (Velocità inline + Stato + Azioni rapide)
        _viewBot.Controls.Add(CreateSectionHeader("BOT", new Point(2, 157)));

        var botCard = new ModCardPanel
        {
            Location = new Point(0, 174),
            Size = new Size(244, 96)
        };
        botCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 10, 37, botCard.Width - 10, 37);
        };

        var lblSpeed = new Label
        {
            Text = "Velocità",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(12, 10),
            Size = new Size(88, 18)
        };
        botCard.Controls.Add(lblSpeed);

        _ddSpeed = new DarkDropdown(new[]
        {
            "0.50x", "0.75x", "1.0x", "1.25x", "1.50x", "2.0x", "3.0x"
        }, _config.Speed)
        {
            Location = new Point(132, 6),
            Size = new Size(100, 25)
        };
        botCard.Controls.Add(_ddSpeed);

        _lblStatusDot.Text = "●";
        _lblStatusDot.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblStatusDot.ForeColor = ModTheme.TextMuted;
        _lblStatusDot.BackColor = ModTheme.Surface;
        _lblStatusDot.Location = new Point(11, 43);
        _lblStatusDot.Size = new Size(14, 16);
        botCard.Controls.Add(_lblStatusDot);

        _lblCalibStatus.Text = "In attesa di un disegno...";
        _lblCalibStatus.Font = new Font("Segoe UI", 8f);
        _lblCalibStatus.ForeColor = ModTheme.Text;
        _lblCalibStatus.BackColor = ModTheme.Surface;
        _lblCalibStatus.Location = new Point(26, 43);
        _lblCalibStatus.Size = new Size(206, 16);
        botCard.Controls.Add(_lblCalibStatus);

        _btnAutoCalib = new ModButton("✦  AutoCalibra", primary: false)
        {
            Location = new Point(10, 64),
            Size = new Size(134, 24),
            CornerRadius = 6f
        };
        _btnAutoCalib.Click += (_, _) => RunAutoCalibrate(hideWindow: true);
        botCard.Controls.Add(_btnAutoCalib);

        _btnReset = new ModButton("↺  Reset", primary: false)
        {
            Location = new Point(150, 64),
            Size = new Size(84, 24),
            CornerRadius = 6f
        };
        _btnReset.Click += (_, _) => ResetCalibration();
        botCard.Controls.Add(_btnReset);

        _viewBot.Controls.Add(botCard);

        // D. Pulsante Primario AVVIA / FERMA
        _btnStart = new ModButton("▶   AVVIA", primary: true)
        {
            Location = new Point(0, 280),
            Size = new Size(244, 38),
            CornerRadius = 8f
        };
        _btnStart.Click += (_, _) => ToggleStartStop();
        _viewBot.Controls.Add(_btnStart);

        Controls.Add(_viewBot);

        // ── 4. VISTA 2: TASTI ─────────────────────────────────────────────────
        _viewKeys.Location = new Point(16, 83);
        _viewKeys.Size = new Size(244, 318);
        _viewKeys.BackColor = ModTheme.Base;
        _viewKeys.Visible = false;

        _viewKeys.Controls.Add(CreateSectionHeader("SCORCIATOIE", new Point(2, 0)));

        var keysCard = new ModCardPanel
        {
            Location = new Point(0, 18),
            Size = new Size(244, 168)
        };
        keysCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            for (int r = 1; r < 4; r++)
            {
                int dy = r * 42;
                e.Graphics.DrawLine(pen, 10, dy, keysCard.Width - 10, dy);
            }
        };

        _btnKeyAuto   = AddKeyRecorderRow(keysCard, "AutoCalibra",       _config.HK_Auto,      row: 0);
        _btnKeyReset  = AddKeyRecorderRow(keysCard, "Reset",             _config.HK_Reset,     row: 1);
        _btnKeyStart  = AddKeyRecorderRow(keysCard, "Avvia / Ferma",     _config.HK_Start,     row: 2);
        _btnKeyToggle = AddKeyRecorderRow(keysCard, "Mostra / Nascondi", _config.HK_ToggleGui, row: 3);
        _viewKeys.Controls.Add(keysCard);

        var btnSaveKeys = new ModButton("✓   SALVA", primary: true)
        {
            Location = new Point(0, 200),
            Size = new Size(244, 38),
            CornerRadius = 8f
        };
        btnSaveKeys.Click += (_, _) => SaveAndApplyHotkeys();
        _viewKeys.Controls.Add(btnSaveKeys);

        Controls.Add(_viewKeys);

        // ── 5. FOOTER: PROGRESS BAR SLIM & STATUS ─────────────────────────────
        _progressBar.Location = new Point(16, 410);
        _progressBar.Size = new Size(244, 4);
        Controls.Add(_progressBar);

        UpdateFooterStatusText();
        _lblProgress.Font = new Font("Segoe UI", 7.5f);
        _lblProgress.ForeColor = ModTheme.TextMuted;
        _lblProgress.BackColor = ModTheme.Base;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(16, 418);
        _lblProgress.Size = new Size(244, 16);
        Controls.Add(_lblProgress);
    }

    private static Label CreateSectionHeader(string text, Point loc)
    {
        return new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 7f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Base,
            Location = loc,
            Size = new Size(200, 13)
        };
    }

    private static ModButton CreateHeaderIconButton(string text, Point loc)
    {
        return new ModButton(text, primary: false)
        {
            Location = loc,
            Size = new Size(24, 24),
            CornerRadius = 6f,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            CustomFill = ModTheme.Base,
            CustomHover = ModTheme.SurfaceHover,
            CustomText = ModTheme.TextMuted
        };
    }

    private static void AddTelemetryColumn(Panel parent, string caption, Label valLabel, int x, int w)
    {
        var lblCap = new Label
        {
            Text = caption,
            Font = new Font("Segoe UI", 6.5f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(x, 6),
            Size = new Size(w, 13)
        };
        parent.Controls.Add(lblCap);

        valLabel.Text = "—";
        valLabel.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        valLabel.ForeColor = ModTheme.Text;
        valLabel.BackColor = ModTheme.Surface;
        valLabel.TextAlign = ContentAlignment.MiddleCenter;
        valLabel.Location = new Point(x, 20);
        valLabel.Size = new Size(w, 19);
        parent.Controls.Add(valLabel);
    }

    private ModButton AddKeyRecorderRow(Panel parent, string labelText, string currentKey, int row)
    {
        int y = row * 42;
        var lbl = new Label
        {
            Text = labelText,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = ModTheme.Text,
            BackColor = ModTheme.Surface,
            Location = new Point(12, y + 12),
            Size = new Size(134, 18)
        };
        parent.Controls.Add(lbl);

        var keyBtn = new ModButton(currentKey.ToUpperInvariant(), primary: false)
        {
            Location = new Point(150, y + 8),
            Size = new Size(82, 26),
            CornerRadius = 6f,
            Font = new Font("Segoe UI", 8.25f, FontStyle.Bold)
        };
        keyBtn.Click += (_, _) =>
        {
            _recordingButton = keyBtn;
            _isRecordingKey = true;
            keyBtn.Text = "...";
            keyBtn.IsPrimary = true;
            keyBtn.Invalidate();
        };
        parent.Controls.Add(keyBtn);
        return keyBtn;
    }

    private void OnLiveSyncTick()
    {
        if (_bot.IsRunning)
            return;

        if (!_hookReady)
        {
            _hookReady = GameModPatcher.EnsureHookPreinstalledSilently(out string hookStatus);
            if (_hookReady && !string.IsNullOrEmpty(hookStatus))
                _lblProgress.Text = hookStatus;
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
            _lblPixelVal.Text = $"{pw.ToString("0.0", CultureInfo.InvariantCulture)}px";

            _lblStatusDot.ForeColor = ModTheme.Accent;
            _lblCalibStatus.Text = state.SelectedColorId > 0
                ? $"Colore #{state.SelectedColorId} • {state.TargetCells.Count} pixel"
                : $"Livello {state.Cols}×{state.Rows}";
        }
        else
        {
            _lblPixelVal.Text = "auto";
            _lblStatusDot.ForeColor = ModTheme.Accent;
            _lblCalibStatus.Text = $"Livello {state.Cols}×{state.Rows}";
        }

        return true;
    }

    private void UpdateModTogglesVisuals()
    {
        if (_rowModNoErrors != null)
            _rowModNoErrors.Checked = _modNoErrorsEnabled;
        if (_rowModHighlighter != null)
            _rowModHighlighter.Checked = _modHighlighterEnabled;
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
        UpdateModTogglesVisuals();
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
        if (_recordingButton != null)
        {
            _recordingButton.IsPrimary = false;
            _recordingButton.Invalidate();
        }
        _recordingButton = null;
        _isRecordingKey = false;

        _viewBot.Visible  = showBot;
        _viewKeys.Visible = !showBot;
        _tabMod.Active    = showBot;
        _tabKeys.Active   = !showBot;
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
        else if (_recordingButton == _btnKeyStart)  _recordingButton.Text = _config.HK_Start.ToUpperInvariant();
        else if (_recordingButton == _btnKeyAuto)   _recordingButton.Text = _config.HK_Auto.ToUpperInvariant();
        else if (_recordingButton == _btnKeyReset)  _recordingButton.Text = _config.HK_Reset.ToUpperInvariant();
        else if (_recordingButton == _btnKeyToggle) _recordingButton.Text = _config.HK_ToggleGui.ToUpperInvariant();

        _recordingButton.IsPrimary = false;
        _recordingButton.Invalidate();
        _recordingButton = null;
        _isRecordingKey = false;
    }

    private void SyncConfigFromUi()
    {
        _config.Speed = string.IsNullOrEmpty(_ddSpeed.SelectedItem) ? "1.0x" : _ddSpeed.SelectedItem;

        if (!string.IsNullOrWhiteSpace(_btnKeyAuto.Text) && _btnKeyAuto.Text != "...")
            _config.HK_Auto = _btnKeyAuto.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyReset.Text) && _btnKeyReset.Text != "...")
            _config.HK_Reset = _btnKeyReset.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyStart.Text) && _btnKeyStart.Text != "...")
            _config.HK_Start = _btnKeyStart.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyToggle.Text) && _btnKeyToggle.Text != "...")
            _config.HK_ToggleGui = _btnKeyToggle.Text.Trim().ToUpperInvariant();
    }

    private void SetupTrayIcon()
    {
        var trayMenu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = ModTheme.Surface,
            ForeColor = ModTheme.Text,
            Renderer = new ModMenuRenderer()
        };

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
                    _progressBar.Percent = 0;
                    _btnStart.Text = "▶   AVVIA";
                    _lblProgress.Text = "Stop di emergenza (ESC)";
                    SoftSound.PlayStop();
                    ShowAppWindow();
                }));
                return (IntPtr)1;
            }

            if (isToggle || isStart || isAuto || isReset)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                bool isGameOrBot = (fg == Handle) || NativeMethods.IsColoringPixelsWindow(fg, _lastGameHwnd);

                if (isToggle && (isGameOrBot || !IsTypingKey(_vkToggle)))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(ToggleGuiVisibility));
                    }
                    return (IntPtr)1;
                }

                if (isStart && (_bot.IsRunning || isGameOrBot))
                {
                    if (now - _lastHotkeyTick > 140)
                    {
                        _lastHotkeyTick = now;
                        BeginInvoke(new Action(ToggleStartStop));
                    }
                    return (IntPtr)1;
                }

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
        _lblStatusDot.ForeColor = ModTheme.TextMuted;
        _lblCalibStatus.Text = "Calibrazione resettata";
        SoftSound.PlayClick();
    }

    private bool RunAutoCalibrate(bool hideWindow)
    {
        if (_bot.IsRunning)
            return false;

        SyncConfigFromUi();

        if (hideWindow && Visible)
            HideAppWindow();

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SoftSound.PlayStop();
            _lblStatusDot.ForeColor = ModTheme.TextMuted;
            _lblCalibStatus.Text = "Coloring Pixels non aperto";
            ShowAppWindow();
            return false;
        }

        _lastGameHwnd = gameHwnd;
        NativeMethods.SetForegroundWindow(gameHwnd);
        Thread.Sleep(70);

        if (!RefreshLiveTelemetryUi(requestFresh: true) || _lastState == null)
        {
            SoftSound.PlayStop();
            _lblStatusDot.ForeColor = ModTheme.TextMuted;
            _lblCalibStatus.Text = "Apri un disegno nel gioco";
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
            _progressBar.Percent = 0;
            _btnStart.Text = "▶   AVVIA";
            _lblProgress.Text = "Fermato";
            SoftSound.PlayStop();
            ShowAppWindow();
            return;
        }

        SyncConfigFromUi();
        _config.SaveSettingsOnly();

        if (Visible)
            HideAppWindow();

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SoftSound.PlayStop();
            _lblProgress.Text = "Apri Coloring Pixels prima di avviare";
            ShowAppWindow();
            return;
        }

        _lastGameHwnd = gameHwnd;
        _btnStart.Text = "■   FERMA";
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
        _progressBar.Percent = pct;
        _lblProgress.Text = statusText;
    }

    private void OnBotFinished(string message, bool completed)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnBotFinished(message, completed)));
            return;
        }

        _btnStart.Text = "▶   AVVIA";
        _progressBar.Percent = completed ? 100 : 0;
        _lblProgress.Text = completed ? "Completato al 100%" : message;

        if (completed)
            SoftSound.PlayComplete();
        else
            SoftSound.PlayStop();

        ShowAppWindow();
    }
}
