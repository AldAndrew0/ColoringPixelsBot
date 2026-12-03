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
/// View pura MVP del Mod Menu multi-gioco con UI/UX visiva dinamica per gioco:
/// - Picker visivi a 1 click (quadratini colore evidenziatore con × spento, icone pennello, icone eventi).
/// - Icone (i) + tooltip descrittivi scuri al passaggio del cursore su ogni controllo.
/// </summary>
internal sealed class MainForm : Form, IModMenuView
{
    private const int CS_DROPSHADOW = 0x00020000;
    private const string GameLabelPixels = "Coloring Pixels";
    private const string GameLabelVoxels = "Coloring Voxels";
    private const string GameLabelWool   = "WooLoop";

    private volatile bool _isWindowVisible = true;
    private volatile bool _isRecordingKey;
    private AppSettings _currentSettings = new();
    private GameTarget _activeGame = GameTarget.ColoringPixels;

    private TrayIconController? _trayController;
    private readonly ModToolTip _toolTip = new();
    private Bitmap? _genericAppBmp;
    private Bitmap? _pixelsPanelBmp;
    private Bitmap? _voxelsPanelBmp;
    private Bitmap? _woolPanelBmp;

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
    private GameModMenuPanel _woolPanel   = null!;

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
    public event Action<int>? HighlightSwatchChanged;
    public event Action<int>? BrushRadiusChanged;
    public event Action<int>? SeasonalOverrideChanged;
    public event Action? FocusMissingPixelRequested;
    public event Action? CompleteActiveColorRequested;
    public event Action? StartStopRequested;
    public event Action? SaveHotkeysRequested;
    public event Action? ToggleVisibilityRequested;

    private GameModMenuPanel ActivePanel => _activeGame switch
    {
        GameTarget.ColoringVoxels => _voxelsPanel,
        GameTarget.WooLoop        => _woolPanel,
        _                         => _pixelsPanel
    };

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
        ClientSize = new Size(336, 616);
        BackColor = ModTheme.Base;
        ForeColor = ModTheme.Text;
        Font = new Font("Consolas", 9f, FontStyle.Regular);

        LoadAppIcon();
        _pixelsPanelBmp = LoadDedicatedPixelsIcon();
        _voxelsPanelBmp = ModTheme.CreateVoxelPanelIcon(18);
        _woolPanelBmp   = ModTheme.CreateWooLoopPanelIcon(18);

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
            _toolTip.Dispose();
            _genericAppBmp?.Dispose();
            _pixelsPanelBmp?.Dispose();
            _voxelsPanelBmp?.Dispose();
            _woolPanelBmp?.Dispose();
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
        // ── 1. HEADER GENERICO MULTI-GIOCO ────────────────────────────────────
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
        _toolTip.SetToolTip(_btnHide, "Nascondi nella tray (premi N per riaprire)");
        _headerPanel.Controls.Add(_btnHide);

        _btnClose = CreateHeaderIconButton("✕", new Point(Width - 39, 7));
        _btnClose.Click += (_, _) => Close();
        _toolTip.SetToolTip(_btnClose, "Chiudi PixelBot");
        _headerPanel.Controls.Add(_btnClose);

        Controls.Add(_headerPanel);

        // ── 2. SELETTORE GIOCO IN ALTO ────────────────────────────────────────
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

        _ddGameSelector = new DarkDropdown(new[] { GameLabelPixels, GameLabelVoxels, GameLabelWool }, GameLabelPixels)
        {
            Location = new Point(64, 5),
            Size = new Size(254, 28)
        };
        _ddGameSelector.SelectionChanged += val =>
        {
            GameTarget target = val switch
            {
                GameLabelVoxels => GameTarget.ColoringVoxels,
                GameLabelWool   => GameTarget.WooLoop,
                _               => GameTarget.ColoringPixels
            };
            GameSelected?.Invoke(target);
        };
        _toolTip.SetToolTip(_ddGameSelector, "Scegli il gioco da controllare (si aggiorna anche in automatico all'avvio)");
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

        // ── 4. VISTA 1: 3 MOD MENU SEPARATI ───────────────────────────────────
        _viewBot.Location = new Point(16, 131);
        _viewBot.Size = new Size(304, 440);
        _viewBot.BackColor = ModTheme.Base;
        _viewBot.Tag = "base";

        _pixelsPanel = BuildGamePanel(
            is3D: false,
            cap1: "GRIGLIA", cap2: "COLORI", cap3: "PIXEL",
            focusLabel: "◎  TROVA PIXEL",
            focusTip: "Centra la camera sul prossimo pixel non colorato",
            panelIcon: _pixelsPanelBmp,
            modHeader: "MOD PIXELS",
            defaultStatus: "Apri Coloring Pixels");

        _voxelsPanel = BuildGamePanel(
            is3D: true,
            cap1: "LAYER", cap2: "COLORI", cap3: "VOXEL",
            focusLabel: "◎  TROVA VOXEL",
            focusTip: "Centra la camera 3D sul prossimo voxel mancante",
            panelIcon: _voxelsPanelBmp,
            modHeader: "MOD VOXELS",
            defaultStatus: "Apri Coloring Voxels");

        _woolPanel = BuildWooLoopPanel();

        _pixelsPanel.Root.Visible = true;
        _voxelsPanel.Root.Visible = false;
        _woolPanel.Root.Visible   = false;

        _viewBot.Controls.Add(_pixelsPanel.Root);
        _viewBot.Controls.Add(_voxelsPanel.Root);
        _viewBot.Controls.Add(_woolPanel.Root);
        Controls.Add(_viewBot);

        // ── 5. VISTA 2: TASTI (SOLO 2 SCORCIATOIE) ────────────────────────────
        _viewKeys.Location = new Point(16, 131);
        _viewKeys.Size = new Size(304, 434);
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

        _btnKeyStart  = AddKeyRecorderRow(keysCard, "Avvia / Ferma",     @"\", row: 0, "Avvia o ferma il bot in qualsiasi momento (anche da nascosta)");
        _btnKeyToggle = AddKeyRecorderRow(keysCard, "Mostra / Nascondi", "N",  row: 1, "Mostra o nasconde la finestra del Mod Menu");
        _viewKeys.Controls.Add(keysCard);

        var btnSaveKeys = new ModButton("✓  SALVA", primary: true)
        {
            Location = new Point(0, 126),
            Size = new Size(304, 42)
        };
        btnSaveKeys.Click += (_, _) => SaveHotkeysRequested?.Invoke();
        _toolTip.SetToolTip(btnSaveKeys, "Salva le scorciatoie scelte");
        _viewKeys.Controls.Add(btnSaveKeys);

        Controls.Add(_viewKeys);

        // ── 6. FOOTER ─────────────────────────────────────────────────────────
        _progressBar.Location = new Point(16, 578);
        _progressBar.Size = new Size(304, 10);
        Controls.Add(_progressBar);

        _lblProgress.Font = new Font("Consolas", 8f, FontStyle.Bold);
        _lblProgress.ForeColor = ModTheme.TextMuted;
        _lblProgress.BackColor = ModTheme.Base;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(16, 592);
        _lblProgress.Size = new Size(304, 18);
        _lblProgress.Tag = "base_muted";
        Controls.Add(_lblProgress);
    }

    private GameModMenuPanel BuildGamePanel(
        bool is3D,
        string cap1, string cap2, string cap3,
        string focusLabel,
        string focusTip,
        Bitmap? panelIcon,
        string modHeader,
        string defaultStatus)
    {
        var panel = new GameModMenuPanel { Is3D = is3D };
        panel.Root.Location = new Point(0, 0);
        panel.Root.Size = new Size(304, 440);
        panel.Root.BackColor = ModTheme.Base;
        panel.Root.Tag = "base";

        // A. Telemetria Live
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

        AddTelemetryColumn(telemetryBar, cap1, panel.Val1, x: 4,   w: 94, accentValue: true);
        AddTelemetryColumn(telemetryBar, cap2, panel.Val2, x: 105, w: 94, accentValue: false);
        AddTelemetryColumn(telemetryBar, cap3, panel.Val3, x: 207, w: 93, accentValue: false);
        panel.Root.Controls.Add(telemetryBar);

        // B. Azioni Principali (AVVIA BOT + COLORE affiancati, TROVA largo sotto)
        panel.BtnStart = new ModButton("▶  AVVIA BOT", primary: true)
        {
            Location = new Point(0, 58),
            Size = new Size(192, 44)
        };
        panel.BtnStart.Click += (_, _) => StartStopRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnStart, "Completa automaticamente tutto il livello in-engine senza usare il mouse");
        panel.Root.Controls.Add(panel.BtnStart);

        panel.BtnCompleteColor = new ModButton("⚡ COLORE", primary: false)
        {
            Location = new Point(198, 58),
            Size = new Size(106, 44)
        };
        panel.BtnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnCompleteColor, "Completa subito solo il colore selezionato");
        panel.Root.Controls.Add(panel.BtnCompleteColor);

        panel.BtnFocusMissing = new ModButton(focusLabel, primary: false)
        {
            Location = new Point(0, 108),
            Size = new Size(304, 32)
        };
        panel.BtnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnFocusMissing, focusTip);
        panel.Root.Controls.Add(panel.BtnFocusMissing);

        // C. Intestazione Mod Menu con icona dedicata del gioco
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

        // D. Card Mod In-Game 100% visiva (Toggle No-Errori + Swatch Colori + Icone Pennello + Icone Eventi)
        var modCard = new ModCardPanel
        {
            Location = new Point(0, 166),
            Size = new Size(304, 210)
        };
        modCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 12, 42,  modCard.Width - 12, 42);
            e.Graphics.DrawLine(pen, 12, 103, modCard.Width - 12, 103);
            e.Graphics.DrawLine(pen, 12, 146, modCard.Width - 12, 146);
        };

        // Riga 1: No-Errori + (i) — griglia allineata x = 14 .. 290
        const string tipNoErrors = "Blocca gli errori: impedisce di colorare caselle del numero sbagliato";
        panel.RowNoErrors = new ModToggleRow("No-Errori")
        {
            Location = new Point(10, 5),
            Size = new Size(260, 35),
            ShowBottomDivider = false
        };
        panel.RowNoErrors.Click += (_, _) => ToggleNoErrorsRequested?.Invoke();
        _toolTip.SetToolTip(panel.RowNoErrors, tipNoErrors);
        modCard.Controls.Add(panel.RowNoErrors);
        AddInfoBadge(modCard, new Point(274, 14), tipNoErrors);

        // Riga 2: Evidenziatore (quadratini colore visivi, × = spento) + (i)
        const string tipHighlight = "Evidenzia le caselle del colore attivo: × spegne, i quadratini scelgono colori rari ad alto contrasto, ✦ mostra l'anteprima";
        modCard.Controls.Add(new Label
        {
            Text = "Evidenziatore",
            Font = new Font("Consolas", 8.75f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 48),
            Size = new Size(150, 16),
            Tag = "surface_muted"
        });
        AddInfoBadge(modCard, new Point(274, 47), tipHighlight);

        panel.HighlightPicker = new HighlightColorPicker(_toolTip)
        {
            Location = new Point(14, 68),
            Size = new Size(276, 28)
        };
        panel.HighlightPicker.SelectionChanged += code => HighlightSwatchChanged?.Invoke(code);
        modCard.Controls.Add(panel.HighlightPicker);

        // Riga 3: Pennello (3 icone griglia 1×1, 3×3, 5×5) + (i)
        const string tipBrush = "Allarga il pennello manuale (1×1, 3×3 o 5×5) senza mai fare errori";
        modCard.Controls.Add(new Label
        {
            Text = "Pennello",
            Font = new Font("Consolas", 8.75f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 116),
            Size = new Size(100, 18),
            Tag = "surface_muted"
        });

        panel.BrushPicker = new BrushIconPicker(_toolTip)
        {
            Location = new Point(134, 110),
            Size = new Size(132, 30)
        };
        panel.BrushPicker.RadiusChanged += r => BrushRadiusChanged?.Invoke(r);
        modCard.Controls.Add(panel.BrushPicker);
        AddInfoBadge(modCard, new Point(274, 117), tipBrush);

        // Riga 4: Evento (icone stagionali + Anti-Neve) + (i)
        const string tipEvents = "Forza un tema stagionale oppure scegli il cerchio rosso per disattivare neve ed effetti";
        modCard.Controls.Add(new Label
        {
            Text = "Evento",
            Font = new Font("Consolas", 8.75f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 152),
            Size = new Size(120, 16),
            Tag = "surface_muted"
        });
        AddInfoBadge(modCard, new Point(274, 151), tipEvents);

        panel.EventPicker = new EventIconPicker(includeDiwali: !is3D, _toolTip)
        {
            Location = new Point(14, 172),
            Size = new Size(276, 30)
        };
        panel.EventPicker.EventSelected += code => SeasonalOverrideChanged?.Invoke(code);
        modCard.Controls.Add(panel.EventPicker);

        panel.Root.Controls.Add(modCard);

        // E. Card Stato Live compatta
        panel.Root.Controls.Add(CreateSectionHeader("STATO LIVE", new Point(2, 383)));

        var statusCard = new ModCardPanel
        {
            Location = new Point(0, 400),
            Size = new Size(304, 36)
        };

        panel.StatusDot.Text = is3D ? "◆" : "●";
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
        return panel;
    }

    private GameModMenuPanel BuildWooLoopPanel()
    {
        var panel = new GameModMenuPanel { Is3D = false };
        panel.Root.Location = new Point(0, 0);
        panel.Root.Size = new Size(304, 440);
        panel.Root.BackColor = ModTheme.Base;
        panel.Root.Tag = "base";

        // A. Telemetria Live WooLoop (FILI | PIOLI | PASSI)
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

        AddTelemetryColumn(telemetryBar, "FILI",  panel.Val1, x: 10,  w: 88, accentValue: true);
        AddTelemetryColumn(telemetryBar, "PIOLI", panel.Val2, x: 105, w: 94, accentValue: false);
        AddTelemetryColumn(telemetryBar, "PASSI", panel.Val3, x: 207, w: 87, accentValue: false);
        panel.Root.Controls.Add(telemetryBar);

        // B. Azioni Principali (AVVIA BOT + FILO affiancati, TROVA PIOLO largo sotto)
        panel.BtnStart = new ModButton("▶  AVVIA BOT", primary: true)
        {
            Location = new Point(0, 58),
            Size = new Size(192, 44)
        };
        panel.BtnStart.Click += (_, _) => StartStopRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnStart, "Completa automaticamente tutti i fili del livello in-engine senza usare il mouse");
        panel.Root.Controls.Add(panel.BtnStart);

        panel.BtnCompleteColor = new ModButton("⚡ FILO", primary: false)
        {
            Location = new Point(198, 58),
            Size = new Size(106, 44)
        };
        panel.BtnCompleteColor.Click += (_, _) => CompleteActiveColorRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnCompleteColor, "Completa subito solo il filo selezionato");
        panel.Root.Controls.Add(panel.BtnCompleteColor);

        panel.BtnFocusMissing = new ModButton("◎  TROVA PIOLO", primary: false)
        {
            Location = new Point(0, 108),
            Size = new Size(304, 32)
        };
        panel.BtnFocusMissing.Click += (_, _) => FocusMissingPixelRequested?.Invoke();
        _toolTip.SetToolTip(panel.BtnFocusMissing, "Centra la camera sul prossimo piolo da avvolgere");
        panel.Root.Controls.Add(panel.BtnFocusMissing);

        // C. Intestazione Mod Menu WooLoop con icona dedicata gomitolo/piolo
        if (_woolPanelBmp != null)
        {
            panel.Root.Controls.Add(new PictureBox
            {
                Location = new Point(2, 145),
                Size = new Size(18, 18),
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Color.Transparent,
                Image = _woolPanelBmp
            });
            panel.Root.Controls.Add(CreateSectionHeader("MOD WOOLOOP", new Point(25, 147)));
        }
        else
        {
            panel.Root.Controls.Add(CreateSectionHeader("MOD WOOLOOP", new Point(2, 148)));
        }

        // D. Card Mod In-Game WooLoop (No-Errori + Evento Stagionale/Anti-Neve)
        var modCard = new ModCardPanel
        {
            Location = new Point(0, 166),
            Size = new Size(304, 110)
        };
        modCard.Paint += (_, e) =>
        {
            using var pen = new Pen(ModTheme.Hairline, 1f);
            e.Graphics.DrawLine(pen, 12, 42, modCard.Width - 12, 42);
        };

        const string tipNoErrors = "Blocca gli errori: impedisce il fallimento sui pioli sbagliati e rende più fluida la guida del filo";
        panel.RowNoErrors = new ModToggleRow("No-Errori")
        {
            Location = new Point(10, 5),
            Size = new Size(260, 35),
            ShowBottomDivider = false
        };
        panel.RowNoErrors.Click += (_, _) => ToggleNoErrorsRequested?.Invoke();
        _toolTip.SetToolTip(panel.RowNoErrors, tipNoErrors);
        modCard.Controls.Add(panel.RowNoErrors);
        AddInfoBadge(modCard, new Point(274, 14), tipNoErrors);

        const string tipEvents = "Forza un tema stagionale live oppure scegli il cerchio rosso per disattivare neve ed effetti";
        modCard.Controls.Add(new Label
        {
            Text = "Evento",
            Font = new Font("Consolas", 8.75f, FontStyle.Bold),
            ForeColor = ModTheme.TextMuted,
            BackColor = ModTheme.Surface,
            Location = new Point(14, 49),
            Size = new Size(120, 16),
            Tag = "surface_muted"
        });
        AddInfoBadge(modCard, new Point(274, 48), tipEvents);

        panel.EventPicker = new EventIconPicker(includeDiwali: false, _toolTip)
        {
            Location = new Point(14, 70),
            Size = new Size(276, 30)
        };
        panel.EventPicker.EventSelected += code => SeasonalOverrideChanged?.Invoke(code);
        modCard.Controls.Add(panel.EventPicker);

        panel.Root.Controls.Add(modCard);

        // E. Card Stato Live compatta
        panel.Root.Controls.Add(CreateSectionHeader("STATO LIVE", new Point(2, 286)));

        var statusCard = new ModCardPanel
        {
            Location = new Point(0, 303),
            Size = new Size(304, 36)
        };

        panel.StatusDot.Text = "◉";
        panel.StatusDot.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusDot.ForeColor = ModTheme.TextMuted;
        panel.StatusDot.BackColor = ModTheme.Surface;
        panel.StatusDot.Location = new Point(12, 10);
        panel.StatusDot.Size = new Size(14, 16);
        panel.StatusDot.Tag = "status_dot";
        statusCard.Controls.Add(panel.StatusDot);

        panel.StatusText.Text = "Apri WooLoop";
        panel.StatusText.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        panel.StatusText.ForeColor = ModTheme.Text;
        panel.StatusText.BackColor = ModTheme.Surface;
        panel.StatusText.Location = new Point(28, 10);
        panel.StatusText.Size = new Size(262, 16);
        panel.StatusText.Tag = "surface_text";
        statusCard.Controls.Add(panel.StatusText);

        panel.Root.Controls.Add(statusCard);
        return panel;
    }

    private void AddInfoBadge(Control parent, Point location, string tooltipText)
    {
        var badge = new InfoBadge { Location = location };
        _toolTip.SetToolTip(badge, tooltipText);
        parent.Controls.Add(badge);
    }

    private void ApplyCurrentThemeToUi()
    {
        SuspendLayout();
        try
        {
            BackColor = ModTheme.Base;
            ForeColor = ModTheme.Text;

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
            else if (c is HighlightColorPicker or BrushIconPicker or EventIconPicker or InfoBadge)
            {
                c.Invalidate();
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
                    case "base":           c.BackColor = ModTheme.Base; break;
                    case "base_text":      c.BackColor = ModTheme.Base;    c.ForeColor = ModTheme.Text; break;
                    case "base_muted":     c.BackColor = ModTheme.Base;    c.ForeColor = ModTheme.TextMuted; break;
                    case "section":        c.BackColor = ModTheme.Base;    c.ForeColor = ModTheme.Accent; break;
                    case "badge":          c.BackColor = ModTheme.Accent;  c.ForeColor = ModTheme.TextOnAccent; break;
                    case "surface_text":   c.BackColor = ModTheme.Surface; c.ForeColor = ModTheme.Text; break;
                    case "surface_muted":  c.BackColor = ModTheme.Surface; c.ForeColor = ModTheme.TextMuted; break;
                    case "surface_accent": c.BackColor = ModTheme.Surface; c.ForeColor = ModTheme.Accent; break;
                    case "status_dot":     c.BackColor = ModTheme.Surface; break;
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

    private ModButton AddKeyRecorderRow(Panel parent, string labelText, string initialKey, int row, string tipText)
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
        _toolTip.SetToolTip(keyBtn, tipText);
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

        _ddGameSelector.SelectedItem = target switch
        {
            GameTarget.ColoringVoxels => GameLabelVoxels,
            GameTarget.WooLoop        => GameLabelWool,
            _                         => GameLabelPixels
        };
        _pixelsPanel.Root.Visible = target == GameTarget.ColoringPixels;
        _voxelsPanel.Root.Visible = target == GameTarget.ColoringVoxels;
        _woolPanel.Root.Visible   = target == GameTarget.WooLoop;

        // Adatta armoniosamente l'altezza della finestra (compatta su WooLoop senza spazi vuoti)
        bool isWool = target == GameTarget.WooLoop;
        int formH   = isWool ? 514 : 616;
        int viewH   = isWool ? 342 : 440;
        if (ClientSize.Height != formH)
        {
            ClientSize = new Size(336, formH);
            _viewBot.Size = new Size(304, viewH);
            _viewKeys.Size = new Size(304, viewH - 6);
            _progressBar.Location = new Point(16, formH - 38);
            _lblProgress.Location = new Point(16, formH - 24);
        }

        ApplyCurrentThemeToUi();
    }

    public void SetModStates(ModStates states)
    {
        ActivePanel.RowNoErrors.Checked = states.NoErrorsEnabled;
    }

    public void SetHighlightSelection(int swatchCode)
    {
        if (ActivePanel.HighlightPicker != null)
            ActivePanel.HighlightPicker.SelectedCode = swatchCode;
    }

    public void SetBrushRadius(int radius)
    {
        if (ActivePanel.BrushPicker != null)
            ActivePanel.BrushPicker.SelectedRadius = radius;
    }

    public void SetSeasonalOverride(int seasonalCode)
    {
        ActivePanel.EventPicker.SelectedCode = seasonalCode;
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
        _woolPanel.BtnStart.Text   = txt;
        _pixelsPanel.BtnStart.Invalidate();
        _voxelsPanel.BtnStart.Invalidate();
        _woolPanel.BtnStart.Invalidate();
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
        public HighlightColorPicker? HighlightPicker { get; set; }
        public BrushIconPicker? BrushPicker { get; set; }
        public EventIconPicker EventPicker { get; set; } = null!;
        public Label StatusDot { get; } = new();
        public Label StatusText { get; } = new();
    }
}
