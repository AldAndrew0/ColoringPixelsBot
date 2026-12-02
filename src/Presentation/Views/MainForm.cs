using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;
using PixelBot.Infrastructure.Platform;
using PixelBot.Presentation.Controls;
using PixelBot.Presentation.Theme;
using PixelBot.Presentation.Tray;

namespace PixelBot.Presentation.Views;

/// <summary>
/// View pura MVP del Mod Menu: gestisce esclusivamente il layout grafico e inoltra gli eventi al Presenter.
/// </summary>
internal sealed class MainForm : Form, IModMenuView
{
    private const int CS_DROPSHADOW = 0x00020000;

    private volatile bool _isWindowVisible = true;
    private volatile bool _isRecordingKey;
    private AppSettings _currentSettings = new();

    private TrayIconController? _trayController;

    private ModTabButton _tabMod  = null!;
    private ModTabButton _tabKeys = null!;
    private readonly Panel _viewBot  = new();
    private readonly Panel _viewKeys = new();

    private readonly Label _lblGridVal   = new();
    private readonly Label _lblColorsVal = new();
    private readonly Label _lblPixelVal  = new();

    private ModToggleRow _rowModNoErrors    = null!;
    private ModToggleRow _rowModHighlighter = null!;
    private DarkDropdown _ddBrushSize       = null!;
    private DarkDropdown _ddEngineMode      = null!;
    private DarkDropdown _ddSpeed           = null!;
    private ModButton _btnFocusMissing      = null!;
    private ModButton _btnCompleteColor     = null!;
    private ModButton _btnAutoCalib         = null!;
    private ModButton _btnReset             = null!;
    private ModButton _btnStart             = null!;
    private readonly Label _lblStatusDot    = new();
    private readonly Label _lblCalibStatus  = new();
    private readonly ModProgressBar _progressBar = new();
    private readonly Label _lblProgress     = new();

    private ModButton _btnKeyAuto   = null!;
    private ModButton _btnKeyReset  = null!;
    private ModButton _btnKeyStart  = null!;
    private ModButton _btnKeyToggle = null!;
    private ModButton? _recordingButton;

    public IntPtr WindowHandle => IsHandleCreated ? Handle : IntPtr.Zero;
    public bool IsWindowVisible => _isWindowVisible;
    public bool IsRecordingKey => _isRecordingKey;
    public string SelectedEngineMode => _ddEngineMode?.SelectedItem ?? "In-Engine";
    public string SelectedSpeed => _ddSpeed?.SelectedItem ?? "1.0x";

    public event Action? ViewShown;
    public event Action? ViewClosing;
    public event Action? ToggleNoErrorsRequested;
    public event Action? ToggleHighlighterRequested;
    public event Action<int>? BrushRadiusChanged;
    public event Action? FocusMissingPixelRequested;
    public event Action? CompleteActiveColorRequested;
    public event Action? AutoCalibrateRequested;
    public event Action? ResetCalibrationRequested;
    public event Action? StartStopRequested;
    public event Action? SaveHotkeysRequested;
    public event Action? ToggleVisibilityRequested;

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
        Text = AppMetadata.Title;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Opacity = 0.94;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(276, 540);
        BackColor = ModTheme.Base;
        ForeColor = ModTheme.Text;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        LoadAppIcon();

        Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(Math.Max(20, workingArea.Right - Width - 20), 24);

        BuildModMenuUi();
        _trayController = new TrayIconController(
            icon: Icon,
            onShow: ShowAppWindow,
            onToggleVisibility: () => ToggleVisibilityRequested?.Invoke(),
            onStartStop: () => StartStopRequested?.Invoke(),
            onExit: Close);

        HandleCreated += (_, _) => Win32Native.EnableRoundedCorners(Handle);
        Shown += (_, _) =>
        {
            _isWindowVisible = true;
            ViewShown?.Invoke();
        };
        KeyDown += OnFormKeyDown;
        FormClosing += (_, _) =>
        {
            ViewClosing?.Invoke();
            _trayController?.Dispose();
            _trayController = null;
        };
    }

    private void LoadAppIcon()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "PixelBot.ico");
        if (File.Exists(iconPath))
        {
            try { Icon = new Icon(iconPath); } catch { }
        }
        if (Icon == null && !string.IsNullOrEmpty(Environment.ProcessPath))
        {
            try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(ModTheme.Hairline, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    private void BuildModMenuUi()
    {
        // 1. Header draggabile
        var header = new Panel
        {
            Location = new Point(1, 1),
            Size = new Size(Width - 2, 40),
            BackColor = ModTheme.Base,
            Cursor = Cursors.SizeAll
        };
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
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
        picIcon.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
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
        lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        header.Controls.Add(lblTitle);

        var lblBadge = new Label
        {
            Text = "v" + AppMetadata.Version,
            Font = new Font("Segoe UI", 7.25f, FontStyle.Bold),
            ForeColor = ModTheme.Accent,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(104, 11),
            Size = new Size(46, 17),
            Cursor = Cursors.SizeAll
        };
        lblBadge.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        header.Controls.Add(lblBadge);

        var btnHide = CreateHeaderIconButton("—", new Point(Width - 62, 8));
        btnHide.Click += (_, _) => HideAppWindow();
        header.Controls.Add(btnHide);

        var btnClose = CreateHeaderIconButton("✕", new Point(Width - 34, 8));
        btnClose.Click += (_, _) => Close();
        header.Controls.Add(btnClose);

        Controls.Add(header);

        // 2. Tab Bar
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

        // 3. Vista 1: Mod Menu
        _viewBot.Location = new Point(16, 83);
        _viewBot.Size = new Size(244, 416);
        _viewBot.BackColor = ModTheme.Base;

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

        _viewBot.Controls.Add(CreateSectionHeader("MOD IN-GAME", new Point(2, 56)));

        var modCard = new ModCardPanel
        {
            Location = new Point(0, 73),
            Size = new Size(244, 110)
        };

        _rowModNoErrors = new ModToggleRow("No-Errori")
        {
            Location = new Point(2, 2),
            Size = new Size(240, 35),
            ShowBottomDivider = true
        };
        _rowModNoErrors.Click += (_, _) => ToggleNoErrorsRequested?.Invoke();
        modCard.Controls.Add(_rowModNoErrors);

        _rowModHighlighter = new ModToggleRow("Evidenziatore")
        {
            Location = new Point(2, 37),
            Size = new Size(240, 35),
            ShowBottomDivider = true
        };
        _rowModHighlighter.Click += (_, _) => ToggleHighlighterRequested?.Invoke();
        modCard.Controls.Add(_rowModHighlighter);

        var lblBrush = new Label
        {
            Text = "Pennello",
            Font = new Font("Segoe UI", 8.75f),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(12, 81),
            Size = new Size(92, 18)
        };
        modCard.Controls.Add(lblBrush);

        _ddBrushSize = new DarkDropdown(new[] { "1×1", "3×3", "5×5" }, "1×1")
        {
            Location = new Point(156, 77),
            Size = new Size(76, 25)
        };
        _ddBrushSize.SelectionChanged += val =>
        {
            int r = val switch { "3×3" => 1, "5×5" => 2, _ => 0 };
            BrushRadiusChanged?.Invoke(r);
        };
        modCard.Controls.Add(_ddBrushSize);

        _viewBot.Controls.Add(modCard);

        _viewBot.Controls.Add(CreateSectionHeader("BOT", new Point(2, 193)));

        var botCard = new ModCardPanel
        {
            Location = new Point(0, 210),
            Size = new Size(244, 158)
        };
        botCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 10, 36, botCard.Width - 10, 36);
            e.Graphics.DrawLine(pen, 10, 72, botCard.Width - 10, 72);
        };

        var lblEngine = new Label
        {
            Text = "Motore",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(12, 9),
            Size = new Size(88, 18)
        };
        botCard.Controls.Add(lblEngine);

        _ddEngineMode = new DarkDropdown(new[] { "In-Engine", "Cursore" }, "In-Engine")
        {
            Location = new Point(124, 5),
            Size = new Size(108, 25)
        };
        botCard.Controls.Add(_ddEngineMode);

        var lblSpeed = new Label
        {
            Text = "Velocità",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(12, 45),
            Size = new Size(88, 18)
        };
        botCard.Controls.Add(lblSpeed);

        _ddSpeed = new DarkDropdown(new[] { "0.50x", "0.75x", "1.0x", "1.25x", "1.50x", "2.0x", "3.0x", "Istantaneo" }, "1.0x")
        {
            Location = new Point(124, 41),
            Size = new Size(108, 25)
        };
        botCard.Controls.Add(_ddSpeed);

        _lblStatusDot.Text = "●";
        _lblStatusDot.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblStatusDot.ForeColor = ModTheme.TextMuted;
        _lblStatusDot.BackColor = ModTheme.Surface;
        _lblStatusDot.Location = new Point(11, 78);
        _lblStatusDot.Size = new Size(14, 16);
        botCard.Controls.Add(_lblStatusDot);

        _lblCalibStatus.Text = "In attesa di un disegno...";
        _lblCalibStatus.Font = new Font("Segoe UI", 8f);
        _lblCalibStatus.ForeColor = ModTheme.Text;
        _lblCalibStatus.BackColor = ModTheme.Surface;
        _lblCalibStatus.Location = new Point(26, 78);
        _lblCalibStatus.Size = new Size(206, 16);
        botCard.Controls.Add(_lblCalibStatus);

        _btnFocusMissing = new ModButton("◎ Trova", primary: false)
        {
            Location = new Point(10, 99),
            Size = new Size(109, 24),
            CornerRadius = 6f
        };
        _btnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        botCard.Controls.Add(_btnFocusMissing);

        _btnCompleteColor = new ModButton("⚡ Colore", primary: false)
        {
            Location = new Point(125, 99),
            Size = new Size(109, 24),
            CornerRadius = 6f
        };
        _btnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        botCard.Controls.Add(_btnCompleteColor);

        _btnAutoCalib = new ModButton("✦ Calibra", primary: false)
        {
            Location = new Point(10, 127),
            Size = new Size(109, 24),
            CornerRadius = 6f
        };
        _btnAutoCalib.Click += (_, _) => AutoCalibrateRequested?.Invoke();
        botCard.Controls.Add(_btnAutoCalib);

        _btnReset = new ModButton("↺ Reset", primary: false)
        {
            Location = new Point(125, 127),
            Size = new Size(109, 24),
            CornerRadius = 6f
        };
        _btnReset.Click += (_, _) => ResetCalibrationRequested?.Invoke();
        botCard.Controls.Add(_btnReset);

        _viewBot.Controls.Add(botCard);

        _btnStart = new ModButton("▶   AVVIA", primary: true)
        {
            Location = new Point(0, 378),
            Size = new Size(244, 38),
            CornerRadius = 8f
        };
        _btnStart.Click += (_, _) => StartStopRequested?.Invoke();
        _viewBot.Controls.Add(_btnStart);

        Controls.Add(_viewBot);

        // 4. Vista 2: Tasti
        _viewKeys.Location = new Point(16, 83);
        _viewKeys.Size = new Size(244, 416);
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
                e.Graphics.DrawLine(pen, 10, r * 42, keysCard.Width - 10, r * 42);
        };

        _btnKeyAuto   = AddKeyRecorderRow(keysCard, "AutoCalibra",       "F1", row: 0);
        _btnKeyReset  = AddKeyRecorderRow(keysCard, "Reset",             "F2", row: 1);
        _btnKeyStart  = AddKeyRecorderRow(keysCard, "Avvia / Ferma",     @"\", row: 2);
        _btnKeyToggle = AddKeyRecorderRow(keysCard, "Mostra / Nascondi", "N",  row: 3);
        _viewKeys.Controls.Add(keysCard);

        var btnSaveKeys = new ModButton("✓   SALVA", primary: true)
        {
            Location = new Point(0, 200),
            Size = new Size(244, 38),
            CornerRadius = 8f
        };
        btnSaveKeys.Click += (_, _) => SaveHotkeysRequested?.Invoke();
        _viewKeys.Controls.Add(btnSaveKeys);

        Controls.Add(_viewKeys);

        // 5. Footer
        _progressBar.Location = new Point(16, 508);
        _progressBar.Size = new Size(244, 4);
        Controls.Add(_progressBar);

        _lblProgress.Font = new Font("Segoe UI", 7.5f);
        _lblProgress.ForeColor = ModTheme.TextMuted;
        _lblProgress.BackColor = ModTheme.Base;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(16, 516);
        _lblProgress.Size = new Size(244, 16);
        Controls.Add(_lblProgress);
    }

    private static Label CreateSectionHeader(string text, Point loc) => new()
    {
        Text = text,
        Font = new Font("Segoe UI", 7f, FontStyle.Bold),
        ForeColor = ModTheme.TextMuted,
        BackColor = ModTheme.Base,
        Location = loc,
        Size = new Size(200, 13)
    };

    private static ModButton CreateHeaderIconButton(string text, Point loc) => new(text, primary: false)
    {
        Location = loc,
        Size = new Size(24, 24),
        CornerRadius = 6f,
        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
        CustomFill = ModTheme.Base,
        CustomHover = ModTheme.SurfaceHover,
        CustomText = ModTheme.TextMuted
    };

    private static void AddTelemetryColumn(Panel parent, string caption, Label valLabel, int x, int w)
    {
        parent.Controls.Add(new Label
        {
            Text = caption,
            Font = new Font("Segoe UI", 6.5f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(x, 6),
            Size = new Size(w, 13)
        });

        valLabel.Text = "—";
        valLabel.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        valLabel.ForeColor = ModTheme.Text;
        valLabel.BackColor = ModTheme.Surface;
        valLabel.TextAlign = ContentAlignment.MiddleCenter;
        valLabel.Location = new Point(x, 20);
        valLabel.Size = new Size(w, 19);
        parent.Controls.Add(valLabel);
    }

    private ModButton AddKeyRecorderRow(Panel parent, string labelText, string initialKey, int row)
    {
        int y = row * 42;
        parent.Controls.Add(new Label
        {
            Text = labelText,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = ModTheme.Text,
            BackColor = ModTheme.Surface,
            Location = new Point(12, y + 12),
            Size = new Size(134, 18)
        });

        var keyBtn = new ModButton(initialKey, primary: false)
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
            _recordingButton.Text = AppSettings.FormatKeyForDisplay(e.KeyCode);
        else if (_recordingButton == _btnKeyStart)  _recordingButton.Text = _currentSettings.HK_Start.ToUpperInvariant();
        else if (_recordingButton == _btnKeyAuto)   _recordingButton.Text = _currentSettings.HK_Auto.ToUpperInvariant();
        else if (_recordingButton == _btnKeyReset)  _recordingButton.Text = _currentSettings.HK_Reset.ToUpperInvariant();
        else if (_recordingButton == _btnKeyToggle) _recordingButton.Text = _currentSettings.HK_ToggleGui.ToUpperInvariant();

        _recordingButton.IsPrimary = false;
        _recordingButton.Invalidate();
        _recordingButton = null;
        _isRecordingKey = false;
    }

    // ── Implementazione IModMenuView ──────────────────────────────────────────

    public void LoadSettings(AppSettings settings)
    {
        _currentSettings = settings;
        _ddEngineMode.SelectedItem = settings.EngineMode;
        _ddSpeed.SelectedItem      = settings.Speed;
        _btnKeyAuto.Text   = settings.HK_Auto.ToUpperInvariant();
        _btnKeyReset.Text  = settings.HK_Reset.ToUpperInvariant();
        _btnKeyStart.Text  = settings.HK_Start.ToUpperInvariant();
        _btnKeyToggle.Text = settings.HK_ToggleGui.ToUpperInvariant();
        _btnKeyAuto.Invalidate();
        _btnKeyReset.Invalidate();
        _btnKeyStart.Invalidate();
        _btnKeyToggle.Invalidate();
    }

    public AppSettings ReadHotkeysFromView(AppSettings current)
    {
        if (!string.IsNullOrWhiteSpace(_btnKeyAuto.Text) && _btnKeyAuto.Text != "...")
            current.HK_Auto = _btnKeyAuto.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyReset.Text) && _btnKeyReset.Text != "...")
            current.HK_Reset = _btnKeyReset.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyStart.Text) && _btnKeyStart.Text != "...")
            current.HK_Start = _btnKeyStart.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyToggle.Text) && _btnKeyToggle.Text != "...")
            current.HK_ToggleGui = _btnKeyToggle.Text.Trim().ToUpperInvariant();

        _currentSettings = current;
        return current;
    }

    public void SetModStates(ModStates states)
    {
        _rowModNoErrors.Checked = states.NoErrorsEnabled;
        _rowModHighlighter.Checked = states.HighlighterEnabled;
    }

    public void SetBrushRadius(int radius)
    {
        _ddBrushSize.SelectedItem = radius switch { 1 => "3×3", 2 => "5×5", _ => "1×1" };
    }

    public void SetTelemetry(string grid, string colors, string pixel)
    {
        _lblGridVal.Text   = grid;
        _lblColorsVal.Text = colors;
        _lblPixelVal.Text  = pixel;
    }

    public void SetCalibrationStatus(string text, bool isReady)
    {
        _lblStatusDot.ForeColor = isReady ? ModTheme.Accent : ModTheme.TextMuted;
        _lblCalibStatus.Text = text;
    }

    public void SetFooterText(string text) => _lblProgress.Text = text;

    public void SetProgress(int percent) => _progressBar.Percent = percent;

    public void SetRunningState(bool isRunning)
    {
        _btnStart.Text = isRunning ? "■   FERMA" : "▶   AVVIA";
        _btnStart.Invalidate();
    }

    public void ShowModMenuTab() => SwitchView(showBot: true);

    public void HideAppWindow()
    {
        if (Visible)
        {
            _isWindowVisible = false;
            Hide();
        }
    }

    public void ShowAppWindow()
    {
        _isWindowVisible = true;
        if (!Visible)
            Show();

        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        Win32Native.ShowWindow(Handle, Win32Native.SW_RESTORE);
        TopMost = false;
        TopMost = true;
        Activate();
        BringToFront();
        Win32Native.SetForegroundWindow(Handle);
    }

    public void InvokeOnUiThread(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
            BeginInvoke(action);
        else
            action();
    }
}
