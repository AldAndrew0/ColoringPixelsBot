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
/// View pura MVP del Mod Menu multi-gioco con UI/UX dinamica per gioco:
/// - Coloring Pixels (2D): Dark Craft Ardesia + Oro Libro, layout pixel-art 2D ("PIXELBOT").
/// - Coloring Voxels (3D): Isometric Dark Voxel Slate + Ciano Voxel, blocchi 3D estrusi e layout 3D dedicato ("VOXELBOT").
/// </summary>
internal sealed class MainForm : Form, IModMenuView
{
    private const int CS_DROPSHADOW = 0x00020000;
    private const string GameLabelPixels = "Coloring Pixels";
    private const string GameLabelVoxels = "Coloring Voxels";

    private volatile bool _isWindowVisible = true;
    private volatile bool _isRecordingKey;
    private AppSettings _currentSettings = new();
    private GameTarget _activeGame = GameTarget.ColoringPixels;

    private TrayIconController? _trayController;
    private Bitmap? _genericAppBmp;
    private Bitmap? _pixelsPanelBmp;
    private Bitmap? _voxelsPanelBmp;

    private Panel _headerPanel = null!;
    private PictureBox _picIcon = null!;
    private Label _lblTitle = null!;
    private Label _lblBadge = null!;
    private ModButton _btnHide = null!;
    private ModButton _btnClose = null!;

    private Panel _gameBar = null!;
    private DarkDropdown _ddGameSelector = null!;
    private Panel _tabBar = null!;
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
        _pixelsPanelBmp = LoadDedicatedPixelsIcon();
        _voxelsPanelBmp = ModTheme.CreateVoxelPanelIcon(18);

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
            _genericAppBmp?.Dispose();
            _pixelsPanelBmp?.Dispose();
            _voxelsPanelBmp?.Dispose();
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
        if (Icon != null)
        {
            try { _genericAppBmp = new Icon(Icon, 32, 32).ToBitmap(); } catch { }
        }
    }

    private static Bitmap LoadDedicatedPixelsIcon()
    {
        string pIcon = Path.Combine(AppContext.BaseDirectory, "assets", "PixelsIcon.ico");
        if (File.Exists(pIcon))
        {
            try
            {
                using var ic = new Icon(pIcon, 32, 32);
                return ic.ToBitmap();
            }
            catch { }
        }
        return ModTheme.CreatePixelsPanelIcon(18);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var ink = new Pen(ModTheme.PixelBorder, 2f))
            e.Graphics.DrawRectangle(ink, 1, 1, Width - 2, Height - 2);

        using (var topBar = new SolidBrush(ModTheme.Accent))
            e.Graphics.FillRectangle(topBar, 2, 2, Width - 4, ModTheme.CurrentStyle == UiVisualStyle.Voxel3D ? 4 : 3);
    }

    private void BuildModMenuUi()
    {
        // ── 1. HEADER DINAMICO (PIXELBOT 2D ↔ VOXELBOT 3D) ───────────────────
        _headerPanel = new Panel
        {
            Location = new Point(2, 5),
            Size = new Size(Width - 4, 42),
            BackColor = ModTheme.Base,
            Cursor = Cursors.SizeAll,
            Tag = "base"
        };
        _headerPanel.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        _headerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };

        _picIcon = new PictureBox
        {
            Location = new Point(14, 9),
            Size = new Size(22, 22),
            SizeMode = PictureBoxSizeMode.StretchImage,
            BackColor = Color.Transparent,
            Image = _genericAppBmp,
            Cursor = Cursors.SizeAll
        };
        _picIcon.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        _headerPanel.Controls.Add(_picIcon);

        _lblTitle = new Label
        {
            Text = "PIXELBOT",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            ForeColor = ModTheme.Text,
            BackColor = ModTheme.Base,
            Location = new Point(42, 10),
            Size = new Size(86, 22),
            Cursor = Cursors.SizeAll,
            Tag = "base_text"
        };
        _lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        _headerPanel.Controls.Add(_lblTitle);

        _lblBadge = new Label
        {
            Text = "v" + AppMetadata.Version,
            Font = new Font("Consolas", 8f, FontStyle.Bold),
            ForeColor = ModTheme.TextOnAccent,
            BackColor = ModTheme.Accent,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(130, 11),
            Size = new Size(56, 19),
            Cursor = Cursors.SizeAll,
            Tag = "badge"
        };
        _lblBadge.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Win32Native.DragWindow(Handle); };
        _headerPanel.Controls.Add(_lblBadge);

        _btnHide = CreateHeaderIconButton("—", new Point(Width - 72, 7));
        _btnHide.Click += (_, _) => HideAppWindow();
        _headerPanel.Controls.Add(_btnHide);

        _btnClose = CreateHeaderIconButton("✕", new Point(Width - 39, 7));
        _btnClose.Click += (_, _) => Close();
        _headerPanel.Controls.Add(_btnClose);

        Controls.Add(_headerPanel);

        // ── 2. SELETTORE GIOCO IN ALTO (MENU A TENDINA DEDICATO) ──────────────
        _gameBar = new Panel
        {
            Location = new Point(2, 47),
            Size = new Size(Width - 4, 40),
            BackColor = ModTheme.Base,
            Tag = "base"
        };
        _gameBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, _gameBar.Height - 1, _gameBar.Width, _gameBar.Height - 1);
        };

        var lblGame = new Label
        {
            Text = "GIOCO",
            Font = new Font("Consolas", 8f, FontStyle.Bold),
            ForeColor = ModTheme.Accent,
            BackColor = ModTheme.Base,
            Location = new Point(14, 12),
            Size = new Size(46, 16),
            Tag = "section"
        };
        _gameBar.Controls.Add(lblGame);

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
        _gameBar.Controls.Add(_ddGameSelector);
        Controls.Add(_gameBar);

        // ── 3. TAB BAR ────────────────────────────────────────────────────────
        _tabBar = new Panel
        {
            Location = new Point(2, 87),
            Size = new Size(Width - 4, 34),
            BackColor = ModTheme.Base,
            Tag = "base"
        };
        _tabBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.PixelBorder, 2f);
            e.Graphics.DrawLine(pen, 0, _tabBar.Height - 1, _tabBar.Width, _tabBar.Height - 1);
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

        _tabBar.Controls.Add(_tabMod);
        _tabBar.Controls.Add(_tabKeys);
        Controls.Add(_tabBar);

        // ── 4. VISTA 1: 2 MOD MENU SEPARATI CON UX PROPRIA ────────────────────
        _viewBot.Location = new Point(16, 131);
        _viewBot.Size = new Size(304, 426);
        _viewBot.BackColor = ModTheme.Base;
        _viewBot.Tag = "base";

        _pixelsPanel = BuildPixels2DPanel();
        _voxelsPanel = BuildVoxels3DPanel();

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
        _viewKeys.Tag = "base";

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

        // ── 6. FOOTER ─────────────────────────────────────────────────────────
        _progressBar.Location = new Point(16, 564);
        _progressBar.Size = new Size(304, 10);
        Controls.Add(_progressBar);

        _lblProgress.Font = new Font("Consolas", 8f, FontStyle.Bold);
        _lblProgress.ForeColor = ModTheme.TextMuted;
        _lblProgress.BackColor = ModTheme.Base;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(16, 578);
        _lblProgress.Size = new Size(304, 18);
        _lblProgress.Tag = "base_muted";
        Controls.Add(_lblProgress);
    }

    /// <summary>
    /// Mod Menu 1: Coloring Pixels — Dark Craft + Oro Libro, con blocco azioni AVVIA + COLORE affiancati.
    /// </summary>
    private GameModMenuPanel BuildPixels2DPanel()
    {
        var panel = new GameModMenuPanel { Is3D = false };
        panel.Root.Location = new Point(0, 0);
        panel.Root.Size = new Size(304, 426);
        panel.Root.BackColor = ModTheme.Base;
        panel.Root.Tag = "base";

        var telemetryBar = new ModCardPanel
        {
            Location = new Point(0, 0),
            Size = new Size(304, 50)
        };
        telemetryBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 101, 10, 101, 38);
            e.Graphics.DrawLine(pen, 203, 10, 203, 38);
        };

        AddTelemetryColumn(telemetryBar, "GRIGLIA", panel.Val1, x: 4,   w: 94, accentValue: true);
        AddTelemetryColumn(telemetryBar, "COLORI",  panel.Val2, x: 105, w: 94, accentValue: false);
        AddTelemetryColumn(telemetryBar, "PIXEL",   panel.Val3, x: 207, w: 93, accentValue: false);
        panel.Root.Controls.Add(telemetryBar);

        panel.BtnStart = new ModButton("▶  AVVIA BOT", primary: true)
        {
            Location = new Point(0, 58),
            Size = new Size(192, 44)
        };
        panel.BtnStart.Click += (_, _) => StartStopRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnStart);

        panel.BtnCompleteColor = new ModButton("⚡ COLORE", primary: false)
        {
            Location = new Point(198, 58),
            Size = new Size(106, 44)
        };
        panel.BtnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnCompleteColor);

        panel.BtnFocusMissing = new ModButton("◎  TROVA PIXEL", primary: false)
        {
            Location = new Point(0, 108),
            Size = new Size(304, 32)
        };
        panel.BtnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnFocusMissing);

        BuildCommonModAndStatusCards(
            panel,
            panelIcon: _pixelsPanelBmp,
            modHeader: "MOD PIXELS",
            statusHeader: "STATO LIVE",
            defaultStatus: "Apri Coloring Pixels",
            seasonalOptions: new[] { "Auto", "Nessuno", "Halloween", "Natale", "S. Valentino", "S. Patrizio", "Diwali", "Pasqua", "Founders" });

        return panel;
    }

    /// <summary>
    /// Mod Menu 2: Coloring Voxels — Pietra Grafite + Smeraldo Voxel a blocchi estrusi.
    /// </summary>
    private GameModMenuPanel BuildVoxels3DPanel()
    {
        var panel = new GameModMenuPanel { Is3D = true };
        panel.Root.Location = new Point(0, 0);
        panel.Root.Size = new Size(304, 426);
        panel.Root.BackColor = ModTheme.Base;
        panel.Root.Tag = "base";

        var telemetryBar = new ModCardPanel
        {
            Location = new Point(0, 0),
            Size = new Size(304, 50)
        };
        telemetryBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 104, 10, 104, 38);
            e.Graphics.DrawLine(pen, 204, 10, 204, 38);
        };

        AddTelemetryColumn(telemetryBar, "LAYER",  panel.Val1, x: 4,   w: 98, accentValue: true);
        AddTelemetryColumn(telemetryBar, "COLORI", panel.Val2, x: 108, w: 92, accentValue: false);
        AddTelemetryColumn(telemetryBar, "VOXEL",  panel.Val3, x: 208, w: 92, accentValue: false);
        panel.Root.Controls.Add(telemetryBar);

        panel.BtnStart = new ModButton("▶  AVVIA BOT", primary: true)
        {
            Location = new Point(0, 58),
            Size = new Size(192, 44)
        };
        panel.BtnStart.Click += (_, _) => StartStopRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnStart);

        panel.BtnCompleteColor = new ModButton("⚡ COLORE", primary: false)
        {
            Location = new Point(198, 58),
            Size = new Size(106, 44)
        };
        panel.BtnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnCompleteColor);

        panel.BtnFocusMissing = new ModButton("◎  TROVA VOXEL", primary: false)
        {
            Location = new Point(0, 108),
            Size = new Size(304, 32)
        };
        panel.BtnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        panel.Root.Controls.Add(panel.BtnFocusMissing);

        BuildCommonModAndStatusCards(
            panel,
            panelIcon: _voxelsPanelBmp,
            modHeader: "MOD VOXELS",
            statusHeader: "STATO LIVE",
            defaultStatus: "Apri Coloring Voxels",
            seasonalOptions: new[] { "Auto", "Nessuno", "Halloween", "Natale", "S. Valentino", "S. Patrizio", "Pasqua", "Founders" });

        return panel;
    }

    private void BuildCommonModAndStatusCards(
        GameModMenuPanel panel,
        Bitmap? panelIcon,
        string modHeader,
        string statusHeader,
        string defaultStatus,
        string[] seasonalOptions)
    {
        if (panelIcon != null)
        {
            panel.Root.Controls.Add(new PictureBox
            {
                Location = new Point(2, 145),
                Size = new Size(18, 18),
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Color.Transparent,
                Image = panelIcon
            });
            panel.Root.Controls.Add(CreateSectionHeader(modHeader, new Point(25, 147)));
        }
        else
        {
            panel.Root.Controls.Add(CreateSectionHeader(modHeader, new Point(2, 148)));
        }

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
            Size = new Size(144, 20),
            Tag = "surface_muted"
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
            Size = new Size(120, 20),
            Tag = "surface_muted"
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
            Size = new Size(120, 20),
            Tag = "surface_muted"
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
                "Diwali"       => panel.Is3D ? -1 : 5,
                "Pasqua"       => 6,
                "Founders"     => 7,
                _              => -1
            };
            SeasonalOverrideChanged?.Invoke(code);
        };
        modCard.Controls.Add(panel.DdSeasonal);

        panel.Root.Controls.Add(modCard);

        panel.Root.Controls.Add(CreateSectionHeader(statusHeader, new Point(2, 371)));

        var statusCard = new ModCardPanel
        {
            Location = new Point(0, 388),
            Size = new Size(304, 36)
        };

        panel.StatusDot.Text = panel.Is3D ? "◆" : "●";
        panel.StatusDot.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusDot.ForeColor = ModTheme.TextMuted;
        panel.StatusDot.BackColor = ModTheme.Surface;
        panel.StatusDot.Location = new Point(12, 10);
        panel.StatusDot.Size = new Size(14, 16);
        panel.StatusDot.Tag = "status_dot";
        statusCard.Controls.Add(panel.StatusDot);

        panel.StatusText.Text = defaultStatus;
        panel.StatusText.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusText.ForeColor = ModTheme.Text;
        panel.StatusText.BackColor = ModTheme.Surface;
        panel.StatusText.Location = new Point(28, 10);
        panel.StatusText.Size = new Size(262, 16);
        panel.StatusText.Tag = "surface_text";
        statusCard.Controls.Add(panel.StatusText);

        panel.Root.Controls.Add(statusCard);
    }

    private void ApplyCurrentThemeToUi()
    {
        SuspendLayout();
        try
        {
            BackColor = ModTheme.Base;
            ForeColor = ModTheme.Text;

            // Header mantiene sempre l'icona generica del Mod Menu; le icone dedicate vivono dentro i singoli Mod Menu
            _lblTitle.Text = "PIXELBOT";
            _picIcon.Image = _genericAppBmp;

            _btnHide.CustomFill  = ModTheme.Surface;
            _btnHide.CustomHover = ModTheme.SurfaceHover;
            _btnHide.CustomText  = ModTheme.Text;
            _btnClose.CustomFill  = ModTheme.Surface;
            _btnClose.CustomHover = ModTheme.SurfaceHover;
            _btnClose.CustomText  = ModTheme.Text;

            ApplyThemeRecursive(this);
        }
        finally
        {
            ResumeLayout(true);
            Invalidate(true);
        }
    }

    private static void ApplyThemeRecursive(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is DarkDropdown dd)
            {
                dd.RefreshTheme();
            }
            else if (c is ModCardPanel card)
            {
                card.BackColor = ModTheme.Surface;
                card.Invalidate();
            }
            else if (c is ModToggleRow row)
            {
                row.BackColor = ModTheme.Surface;
                row.ForeColor = ModTheme.Text;
                row.Invalidate();
            }
            else if (c is ModTabButton tab)
            {
                tab.BackColor = ModTheme.Base;
                tab.Invalidate();
            }
            else if (c is ModProgressBar bar)
            {
                bar.BackColor = ModTheme.Base;
                bar.Invalidate();
            }
            else if (c is ModButton btn)
            {
                btn.Invalidate();
            }
            else if (c.Tag is string tag)
            {
                switch (tag)
                {
                    case "base":
                        c.BackColor = ModTheme.Base;
                        break;
                    case "base_text":
                        c.BackColor = ModTheme.Base;
                        c.ForeColor = ModTheme.Text;
                        break;
                    case "base_muted":
                        c.BackColor = ModTheme.Base;
                        c.ForeColor = ModTheme.TextMuted;
                        break;
                    case "section":
                        c.BackColor = ModTheme.Base;
                        c.ForeColor = ModTheme.Accent;
                        break;
                    case "badge":
                        c.BackColor = ModTheme.Accent;
                        c.ForeColor = ModTheme.TextOnAccent;
                        break;
                    case "surface_text":
                        c.BackColor = ModTheme.Surface;
                        c.ForeColor = ModTheme.Text;
                        break;
                    case "surface_muted":
                        c.BackColor = ModTheme.Surface;
                        c.ForeColor = ModTheme.TextMuted;
                        break;
                    case "surface_accent":
                        c.BackColor = ModTheme.Surface;
                        c.ForeColor = ModTheme.Accent;
                        break;
                    case "status_dot":
                        c.BackColor = ModTheme.Surface;
                        break;
                }
            }

            if (c.HasChildren)
                ApplyThemeRecursive(c);
        }
    }

    private static Label CreateSectionHeader(string text, Point loc) => new()
    {
        Text = text,
        Font = new Font("Consolas", 8f, FontStyle.Bold),
        ForeColor = ModTheme.Accent,
        BackColor = ModTheme.Base,
        Location = loc,
        Size = new Size(260, 15),
        Tag = "section"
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

    private static void AddTelemetryColumn(Panel parent, string caption, Label valLabel, int x, int w, bool accentValue)
    {
        parent.Controls.Add(new Label
        {
            Text = caption,
            Font = new Font("Consolas", 7.25f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(x, 6),
            Size = new Size(w, 14),
            Tag = "surface_muted"
        });

        valLabel.Text = "—";
        valLabel.Font = new Font("Consolas", 10f, FontStyle.Bold);
        valLabel.ForeColor = accentValue ? ModTheme.Accent : ModTheme.Text;
        valLabel.BackColor = ModTheme.Surface;
        valLabel.TextAlign = ContentAlignment.MiddleCenter;
        valLabel.Location = new Point(x, 21);
        valLabel.Size = new Size(w, 20);
        valLabel.Tag = accentValue ? "surface_accent" : "surface_text";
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
            Size = new Size(162, 18),
            Tag = "surface_text"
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
        ModTheme.ApplyGameTheme(target);

        bool isVoxels = target == GameTarget.ColoringVoxels;
        _ddGameSelector.SelectedItem = isVoxels ? GameLabelVoxels : GameLabelPixels;
        _pixelsPanel.Root.Visible = !isVoxels;
        _voxelsPanel.Root.Visible = isVoxels;

        ApplyCurrentThemeToUi();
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
        public bool Is3D { get; init; }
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
