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
/// View pura MVP del Mod Menu in stile pixel-art Coloring Pixels:
/// menu a tendina in alto per scegliere il gioco + 2 Mod Menu separati (Coloring Pixels 2D e Coloring Voxels 3D).
/// </summary>
internal sealed class MainForm : Form, IModMenuView
{
    private const int CS_DROPSHADOW = 0x00020000;
    private const string GameLabelPixels = "Coloring Pixels (2D)";
    private const string GameLabelVoxels = "Coloring Voxels (3D)";

    private volatile bool _isWindowVisible = true;
    private volatile bool _isRecordingKey;
    private AppSettings _currentSettings = new();
    private GameTarget _activeGame = GameTarget.ColoringPixels;

    private TrayIconController? _trayController;

    private DarkDropdown _ddGameSelector = null!;
    private ModTabButton _tabMod  = null!;
    private ModTabButton _tabKeys = null!;
    private readonly Panel _viewBot  = new();
    private readonly Panel _viewKeys = new();

    private GameModMenuPanel _pixelsPanel = null!;
    private GameModMenuPanel _voxelsPanel = null!;

    private readonly ModProgressBar _progressBar = new();
    private readonly Label _lblProgress = new();

    private ModButton _btnKeyStart  = null!;
    private ModButton _btnKeyToggle = null!;
    private ModButton? _recordingButton;

    public IntPtr WindowHandle => IsHandleCreated ? Handle : IntPtr.Zero;
    public bool IsWindowVisible => _isWindowVisible;
    public bool IsRecordingKey => _isRecordingKey;

    public event Action? ViewShown;
    public event Action? ViewClosing;
    public event Action<GameTarget>? GameSelected;
    public event Action? ToggleNoErrorsRequested;
    public event Action? ToggleHighlighterRequested;
    public event Action<int>? BrushRadiusChanged;
    public event Action<int>? HighlightStyleChanged;
    public event Action<int>? SeasonalOverrideChanged;
    public event Action? FocusMissingPixelRequested;
    public event Action? CompleteActiveColorRequested;
    public event Action? StartStopRequested;
    public event Action? SaveHotkeysRequested;
    public event Action? ToggleVisibilityRequested;

    private GameModMenuPanel ActivePanel => _activeGame == GameTarget.ColoringVoxels ? _voxelsPanel : _pixelsPanel;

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
        Opacity = 0.95;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(336, 602);
        BackColor = ModTheme.Base;
        ForeColor = ModTheme.Text;
        Font = new Font("Consolas", 9f, FontStyle.Regular);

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
        using (var ink = new Pen(ModTheme.PixelBorder, 2f))
            e.Graphics.DrawRectangle(ink, 1, 1, Width - 2, Height - 2);

        using (var topBar = new SolidBrush(ModTheme.Accent))
            e.Graphics.FillRectangle(topBar, 2, 2, Width - 4, 3);
    }

    private void BuildModMenuUi()
    {
        // ── 1. HEADER PIXEL-ART DRAGGABILE ────────────────────────────────────
        var header = new Panel
        {
            Location = new Point(2, 5),
            Size = new Size(Width - 4, 42),
            BackColor = ModTheme.Base,
            Cursor = Cursors.SizeAll
        };
        header.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var picIcon = new PictureBox
        {
            Location = new Point(14, 9),
            Size = new Size(22, 22),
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
            Text = "PIXELBOT",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            ForeColor = ModTheme.Text,
            Location = new Point(42, 10),
            Size = new Size(86, 22),
            Cursor = Cursors.SizeAll
        };
        lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        header.Controls.Add(lblTitle);

        var lblBadge = new Label
        {
            Text = "v" + AppMetadata.Version,
            Font = new Font("Consolas", 8f, FontStyle.Bold),
            ForeColor = ModTheme.TextOnAccent,
            BackColor = ModTheme.Accent,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(130, 11),
            Size = new Size(56, 19),
            Cursor = Cursors.SizeAll
        };
        lblBadge.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        header.Controls.Add(lblBadge);

        var btnHide = CreateHeaderIconButton("—", new Point(Width - 72, 7));
        btnHide.Click += (_, _) => HideAppWindow();
        header.Controls.Add(btnHide);

        var btnClose = CreateHeaderIconButton("✕", new Point(Width - 39, 7));
        btnClose.Click += (_, _) => Close();
        header.Controls.Add(btnClose);

        Controls.Add(header);

        // ── 2. SELETTORE GIOCO IN ALTO (MENU A TENDINA DEDICATO) ──────────────
        var gameBar = new Panel
        {
            Location = new Point(2, 47),
            Size = new Size(Width - 4, 40),
            BackColor = ModTheme.Base
        };
        gameBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, gameBar.Height - 1, gameBar.Width, gameBar.Height - 1);
        };

        var lblGame = new Label
        {
            Text = "GIOCO",
            Font = new Font("Consolas", 8f, FontStyle.Bold),
            ForeColor = ModTheme.Accent,
            BackColor = ModTheme.Base,
            Location = new Point(14, 12),
            Size = new Size(46, 16)
        };
        gameBar.Controls.Add(lblGame);

        _ddGameSelector = new DarkDropdown(new[] { GameLabelPixels, GameLabelVoxels }, GameLabelPixels)
        {
            Location = new Point(64, 5),
            Size = new Size(254, 28)
        };
        _ddGameSelector.SelectionChanged += val =>
        {
            GameTarget target = val == GameLabelVoxels
                ? GameTarget.ColoringVoxels
                : GameTarget.ColoringPixels;
            GameSelected?.Invoke(target);
        };
        gameBar.Controls.Add(_ddGameSelector);
        Controls.Add(gameBar);

        // ── 3. TAB BAR PIXEL-ART ──────────────────────────────────────────────
        var tabBar = new Panel
        {
            Location = new Point(2, 87),
            Size = new Size(Width - 4, 34),
            BackColor = ModTheme.Base
        };
        tabBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, tabBar.Height - 1, tabBar.Width, tabBar.Height - 1);
        };

        int halfW = (Width - 4) / 2;
        _tabMod = new ModTabButton("MOD MENU", active: true)
        {
            Location = new Point(0, 0),
            Size = new Size(halfW, 32)
        };
        _tabMod.Click += (_, _) => SwitchView(showBot: true);

        _tabKeys = new ModTabButton("TASTI", active: false)
        {
            Location = new Point(halfW, 0),
            Size = new Size(Width - 4 - halfW, 32)
        };
        _tabKeys.Click += (_, _) => SwitchView(showBot: false);

        tabBar.Controls.Add(_tabMod);
        tabBar.Controls.Add(_tabKeys);
        Controls.Add(tabBar);

        // ── 4. VISTA 1: CONTENITORE DEI 2 MOD MENU SEPARATI ───────────────────
        _viewBot.Location = new Point(16, 131);
        _viewBot.Size = new Size(304, 426);
        _viewBot.BackColor = ModTheme.Base;

        _pixelsPanel = BuildGamePanel(
            is3D: false,
            cap1: "GRIGLIA", cap2: "COLORI", cap3: "PIXEL",
            focusLabel: "◎ TROVA PIXEL",
            modHeader: "MOD PIXELS (2D)",
            defaultStatus: "Apri Coloring Pixels",
            seasonalOptions: new[] { "Auto", "Nessuno", "Halloween", "Natale", "S. Valentino", "S. Patrizio", "Diwali", "Pasqua", "Founders" });

        _voxelsPanel = BuildGamePanel(
            is3D: true,
            cap1: "LAYER", cap2: "COLORI", cap3: "VOXEL",
            focusLabel: "◎ TROVA VOXEL",
            modHeader: "MOD VOXELS (3D)",
            defaultStatus: "Apri Coloring Voxels",
            seasonalOptions: new[] { "Auto", "Nessuno", "Halloween", "Natale", "S. Valentino", "S. Patrizio", "Pasqua", "Founders" });

        _pixelsPanel.Root.Visible = true;
        _voxelsPanel.Root.Visible = false;

        _viewBot.Controls.Add(_pixelsPanel.Root);
        _viewBot.Controls.Add(_voxelsPanel.Root);
        Controls.Add(_viewBot);

        // ── 5. VISTA 2: TASTI (SOLO 2 SCORCIATOIE) ────────────────────────────
        _viewKeys.Location = new Point(16, 131);
        _viewKeys.Size = new Size(304, 426);
        _viewKeys.BackColor = ModTheme.Base;
        _viewKeys.Visible = false;

        _viewKeys.Controls.Add(CreateSectionHeader("SCORCIATOIE", new Point(2, 0)));

        var keysCard = new ModCardPanel
        {
            Location = new Point(0, 18),
            Size = new Size(304, 94)
        };
        keysCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 12, 46, keysCard.Width - 12, 46);
        };

        _btnKeyStart  = AddKeyRecorderRow(keysCard, "Avvia / Ferma",     @"\", row: 0);
        _btnKeyToggle = AddKeyRecorderRow(keysCard, "Mostra / Nascondi", "N",  row: 1);
        _viewKeys.Controls.Add(keysCard);

        var btnSaveKeys = new ModButton("✓  SALVA", primary: true)
        {
            Location = new Point(0, 126),
            Size = new Size(304, 42)
        };
        btnSaveKeys.Click += (_, _) => SaveHotkeysRequested?.Invoke();
        _viewKeys.Controls.Add(btnSaveKeys);

        Controls.Add(_viewKeys);

        // ── 6. FOOTER PIXEL-ART ───────────────────────────────────────────────
        _progressBar.Location = new Point(16, 564);
        _progressBar.Size = new Size(304, 10);
        Controls.Add(_progressBar);

        _lblProgress.Font = new Font("Consolas", 8f, FontStyle.Bold);
        _lblProgress.ForeColor = ModTheme.TextMuted;
        _lblProgress.BackColor = ModTheme.Base;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(16, 578);
        _lblProgress.Size = new Size(304, 18);
        Controls.Add(_lblProgress);
    }

    private GameModMenuPanel BuildGamePanel(
        bool is3D,
        string cap1, string cap2, string cap3,
        string focusLabel,
        string modHeader,
        string defaultStatus,
        string[] seasonalOptions)
    {
        var panel = new GameModMenuPanel();
        panel.Root.Location = new Point(0, 0);
        panel.Root.Size = new Size(304, 426);
        panel.Root.BackColor = ModTheme.Base;

        // A. Telemetria Live
        var telemetryBar = new ModCardPanel
        {
            Location = new Point(0, 0),
            Size = new Size(304, 48)
        };
        telemetryBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 101, 10, 101, 38);
            e.Graphics.DrawLine(pen, 203, 10, 203, 38);
        };

        AddTelemetryColumn(telemetryBar, cap1, panel.Val1, x: 4,   w: 94);
        AddTelemetryColumn(telemetryBar, cap2, panel.Val2, x: 105, w: 94);
        AddTelemetryColumn(telemetryBar, cap3, panel.Val3, x: 207, w: 93);
        panel.Root.Controls.Add(telemetryBar);

        // B. Pulsanti Azione Principali
        panel.BtnStart = new ModButton("▶  AVVIA BOT", primary: true)
        {
            Location = new Point(0, 56),
            Size = new Size(304, 42)
        };
        panel.BtnStart.Click += (_, _) => StartStopRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnStart);

        panel.BtnCompleteColor = new ModButton("⚡ COLORE", primary: false)
        {
            Location = new Point(0, 105),
            Size = new Size(148, 34)
        };
        panel.BtnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnCompleteColor);

        panel.BtnFocusMissing = new ModButton(focusLabel, primary: false)
        {
            Location = new Point(156, 105),
            Size = new Size(148, 34)
        };
        panel.BtnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnFocusMissing);

        // C. Mod In-Game dedicate
        panel.Root.Controls.Add(CreateSectionHeader(modHeader, new Point(2, 148)));

        var modCard = new ModCardPanel
        {
            Location = new Point(0, 165),
            Size = new Size(304, 198)
        };
        modCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 12, 118, modCard.Width - 12, 118);
            e.Graphics.DrawLine(pen, 12, 158, modCard.Width - 12, 158);
        };

        panel.RowNoErrors = new ModToggleRow("No-Errori")
        {
            Location = new Point(4, 4),
            Size = new Size(296, 37),
            ShowBottomDivider = true
        };
        panel.RowNoErrors.Click += (_, _) => ToggleNoErrorsRequested?.Invoke();
        modCard.Controls.Add(panel.RowNoErrors);

        panel.RowHighlighter = new ModToggleRow("Evidenziatore")
        {
            Location = new Point(4, 41),
            Size = new Size(296, 37),
            ShowBottomDivider = true
        };
        panel.RowHighlighter.Click += (_, _) => ToggleHighlighterRequested?.Invoke();
        modCard.Controls.Add(panel.RowHighlighter);

        modCard.Controls.Add(new Label
        {
            Text = "Colore Evidenzia",
            Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 88),
            Size = new Size(144, 20)
        });

        panel.DdHighlightStyle = new DarkDropdown(new[] { "Grigio", "Ciano", "Giallo", "Anteprima" }, "Grigio")
        {
            Location = new Point(176, 83),
            Size = new Size(116, 28)
        };
        panel.DdHighlightStyle.SelectionChanged += val =>
        {
            int style = val switch { "Ciano" => 1, "Giallo" => 2, "Anteprima" => 3, _ => 0 };
            HighlightStyleChanged?.Invoke(style);
        };
        modCard.Controls.Add(panel.DdHighlightStyle);

        modCard.Controls.Add(new Label
        {
            Text = "Pennello",
            Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 128),
            Size = new Size(120, 20)
        });

        panel.DdBrushSize = new DarkDropdown(new[] { "1×1", "3×3", "5×5" }, "1×1")
        {
            Location = new Point(176, 123),
            Size = new Size(116, 28)
        };
        panel.DdBrushSize.SelectionChanged += val =>
        {
            int r = val switch { "3×3" => 1, "5×5" => 2, _ => 0 };
            BrushRadiusChanged?.Invoke(r);
        };
        modCard.Controls.Add(panel.DdBrushSize);

        modCard.Controls.Add(new Label
        {
            Text = "Evento",
            Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 168),
            Size = new Size(120, 20)
        });

        panel.DdSeasonal = new DarkDropdown(seasonalOptions, "Auto")
        {
            Location = new Point(176, 163),
            Size = new Size(116, 28)
        };
        panel.DdSeasonal.SelectionChanged += val =>
        {
            int code = val switch
            {
                "Nessuno"      => 0,
                "Halloween"    => 1,
                "Natale"       => 2,
                "S. Valentino" => 3,
                "S. Patrizio"  => 4,
                "Diwali"       => is3D ? -1 : 5,
                "Pasqua"       => 6,
                "Founders"     => 7,
                _              => -1
            };
            SeasonalOverrideChanged?.Invoke(code);
        };
        modCard.Controls.Add(panel.DdSeasonal);

        panel.Root.Controls.Add(modCard);

        // D. Card Stato Live compatta
        panel.Root.Controls.Add(CreateSectionHeader("STATO LIVE", new Point(2, 371)));

        var statusCard = new ModCardPanel
        {
            Location = new Point(0, 388),
            Size = new Size(304, 36)
        };

        panel.StatusDot.Text = "●";
        panel.StatusDot.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusDot.ForeColor = ModTheme.TextMuted;
        panel.StatusDot.BackColor = ModTheme.Surface;
        panel.StatusDot.Location = new Point(12, 10);
        panel.StatusDot.Size = new Size(14, 16);
        statusCard.Controls.Add(panel.StatusDot);

        panel.StatusText.Text = defaultStatus;
        panel.StatusText.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusText.ForeColor = ModTheme.Text;
        panel.StatusText.BackColor = ModTheme.Surface;
        panel.StatusText.Location = new Point(28, 10);
        panel.StatusText.Size = new Size(262, 16);
        statusCard.Controls.Add(panel.StatusText);

        panel.Root.Controls.Add(statusCard);
        return panel;
    }

    private static Label CreateSectionHeader(string text, Point loc) => new()
    {
        Text = text,
        Font = new Font("Consolas", 8f, FontStyle.Bold),
        ForeColor = ModTheme.Accent,
        BackColor = ModTheme.Base,
        Location = loc,
        Size = new Size(260, 15)
    };

    private static ModButton CreateHeaderIconButton(string text, Point loc) => new(text, primary: false)
    {
        Location = loc,
        Size = new Size(28, 28),
        Font = new Font("Consolas", 9.5f, FontStyle.Bold),
        CustomFill = ModTheme.Surface,
        CustomHover = ModTheme.SurfaceHover,
        CustomText = ModTheme.Text
    };

    private static void AddTelemetryColumn(Panel parent, string caption, Label valLabel, int x, int w)
    {
        parent.Controls.Add(new Label
        {
            Text = caption,
            Font = new Font("Consolas", 7.25f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(x, 6),
            Size = new Size(w, 14)
        });

        valLabel.Text = "—";
        valLabel.Font = new Font("Consolas", 10f, FontStyle.Bold);
        valLabel.ForeColor = ModTheme.Text;
        valLabel.BackColor = ModTheme.Surface;
        valLabel.TextAlign = ContentAlignment.MiddleCenter;
        valLabel.Location = new Point(x, 21);
        valLabel.Size = new Size(w, 20);
        parent.Controls.Add(valLabel);
    }

    private ModButton AddKeyRecorderRow(Panel parent, string labelText, string initialKey, int row)
    {
        int y = row * 46;
        parent.Controls.Add(new Label
        {
            Text = labelText,
            Font = new Font("Consolas", 9.25f, FontStyle.Bold),
            ForeColor = ModTheme.Text,
            BackColor = ModTheme.Surface,
            Location = new Point(14, y + 14),
            Size = new Size(162, 18)
        });

        var keyBtn = new ModButton(initialKey, primary: false)
        {
            Location = new Point(188, y + 8),
            Size = new Size(102, 30),
            Font = new Font("Consolas", 9f, FontStyle.Bold)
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
        _btnKeyStart.Text  = settings.HK_Start.ToUpperInvariant();
        _btnKeyToggle.Text = settings.HK_ToggleGui.ToUpperInvariant();
        _btnKeyStart.Invalidate();
        _btnKeyToggle.Invalidate();
    }

    public AppSettings ReadHotkeysFromView(AppSettings current)
    {
        if (!string.IsNullOrWhiteSpace(_btnKeyStart.Text) && _btnKeyStart.Text != "...")
            current.HK_Start = _btnKeyStart.Text.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(_btnKeyToggle.Text) && _btnKeyToggle.Text != "...")
            current.HK_ToggleGui = _btnKeyToggle.Text.Trim().ToUpperInvariant();

        _currentSettings = current;
        return current;
    }

    public void SetActiveGame(GameTarget target)
    {
        _activeGame = target;
        bool isVoxels = target == GameTarget.ColoringVoxels;
        _ddGameSelector.SelectedItem = isVoxels ? GameLabelVoxels : GameLabelPixels;
        _pixelsPanel.Root.Visible = !isVoxels;
        _voxelsPanel.Root.Visible = isVoxels;
    }

    public void SetModStates(ModStates states)
    {
        ActivePanel.RowNoErrors.Checked = states.NoErrorsEnabled;
        ActivePanel.RowHighlighter.Checked = states.HighlighterEnabled;
    }

    public void SetBrushRadius(int radius)
    {
        ActivePanel.DdBrushSize.SelectedItem = radius switch { 1 => "3×3", 2 => "5×5", _ => "1×1" };
    }

    public void SetHighlightStyle(int style)
    {
        ActivePanel.DdHighlightStyle.SelectedItem = style switch { 1 => "Ciano", 2 => "Giallo", 3 => "Anteprima", _ => "Grigio" };
    }

    public void SetSeasonalOverride(int seasonalCode)
    {
        string text = seasonalCode switch
        {
            0 => "Nessuno",
            1 => "Halloween",
            2 => "Natale",
            3 => "S. Valentino",
            4 => "S. Patrizio",
            5 => _activeGame == GameTarget.ColoringVoxels ? "Auto" : "Diwali",
            6 => "Pasqua",
            7 => "Founders",
            _ => "Auto"
        };
        ActivePanel.DdSeasonal.SelectedItem = text;
    }

    public void SetTelemetry(string col1, string col2, string col3)
    {
        ActivePanel.Val1.Text = col1;
        ActivePanel.Val2.Text = col2;
        ActivePanel.Val3.Text = col3;
    }

    public void SetCalibrationStatus(string text, bool isReady)
    {
        ActivePanel.StatusDot.ForeColor = isReady ? ModTheme.Accent : ModTheme.TextMuted;
        ActivePanel.StatusText.Text = text;
    }

    public void SetFooterText(string text) => _lblProgress.Text = text;

    public void SetProgress(int percent) => _progressBar.Percent = percent;

    public void SetRunningState(bool isRunning)
    {
        string txt = isRunning ? "■  FERMA BOT" : "▶  AVVIA BOT";
        _pixelsPanel.BtnStart.Text = txt;
        _voxelsPanel.BtnStart.Text = txt;
        _pixelsPanel.BtnStart.Invalidate();
        _voxelsPanel.BtnStart.Invalidate();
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

    private sealed class GameModMenuPanel
    {
        public Panel Root { get; } = new();
        public Label Val1 { get; } = new();
        public Label Val2 { get; } = new();
        public Label Val3 { get; } = new();
        public ModButton BtnStart { get; set; } = null!;
        public ModButton BtnCompleteColor { get; set; } = null!;
        public ModButton BtnFocusMissing { get; set; } = null!;
        public ModToggleRow RowNoErrors { get; set; } = null!;
        public ModToggleRow RowHighlighter { get; set; } = null!;
        public DarkDropdown DdHighlightStyle { get; set; } = null!;
        public DarkDropdown DdBrushSize { get; set; } = null!;
        public DarkDropdown DdSeasonal { get; set; } = null!;
        public Label StatusDot { get; } = new();
        public Label StatusText { get; } = new();
    }
}
