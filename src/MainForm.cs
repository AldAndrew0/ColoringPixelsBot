using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace PixelBot;

internal sealed class MainForm : Form
{
    private const int HOTKEY_ID_TOGGLE_GUI = 1001;
    private const int HOTKEY_ID_EMERGENCY  = 1002;
    private const int HOTKEY_ID_AUTOCALIB  = 1003;
    private const int HOTKEY_ID_RESET      = 1004;
    private const int HOTKEY_ID_STARTSTOP  = 1005;

    private readonly AppConfig _config = new();
    private readonly BotEngine _bot = new();

    private CanvasAnalysisResult? _currentAnalysis;
    private IntPtr _lastGameHwnd = IntPtr.Zero;

    // Controlli Tab 1
    private readonly TextBox _txtGrid = new();
    private readonly TextBox _txtColors = new();
    private readonly ComboBox _cmbSpeed = new();
    private readonly ComboBox _cmbColorSwitch = new();
    private readonly Label _lblCalibStatus = new();
    private readonly Label _lblPos1 = new();
    private readonly Label _lblPos2 = new();
    private readonly ProgressBar _progressBar = new();
    private readonly Label _lblProgress = new();

    // Controlli Tab 2
    private readonly TextBox _txtHKAuto = new();
    private readonly TextBox _txtHKReset = new();
    private readonly TextBox _txtHKStart = new();

    public MainForm()
    {
        Text = AppConfig.AppTitle;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(295, 375);
        BackColor = Color.FromArgb(248, 249, 250);
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "PixelBot.ico");
        if (File.Exists(iconPath))
        {
            try { Icon = new Icon(iconPath); } catch { }
        }

        // Posiziona in alto a destra per non coprire mai il centro del disegno
        Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(Math.Max(20, workingArea.Right - Width - 20), 25);

        BuildUi();

        _bot.ProgressChanged += OnBotProgressChanged;
        _bot.Finished += OnBotFinished;

        Shown += (_, _) => RegisterAllHotkeys();
        FormClosing += (_, _) =>
        {
            _bot.Stop();
            UnregisterAllHotkeys();
        };
    }

    private void BuildUi()
    {
        var lblHeader = new Label
        {
            Text = "🎨 " + AppConfig.AppTitle + " (CV Engine)",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(0, 6),
            Size = new Size(295, 22)
        };
        Controls.Add(lblHeader);

        var tabs = new TabControl
        {
            Location = new Point(6, 32),
            Size = new Size(283, 336)
        };

        var tabBot = new TabPage("🤖 Bot & Calibra") { BackColor = Color.White, Padding = new Padding(8) };
        var tabKeys = new TabPage("⌨ Tasti") { BackColor = Color.White, Padding = new Padding(8) };

        // ── TAB 1: BOT & AUTOCALIBRA ──────────────────────────────────────────
        tabBot.Controls.Add(new Label { Text = "Griglia (NxM):", Location = new Point(12, 16), Size = new Size(95, 20) });
        _txtGrid.Text = _config.Grid;
        _txtGrid.Location = new Point(112, 13);
        _txtGrid.Size = new Size(150, 23);
        tabBot.Controls.Add(_txtGrid);

        tabBot.Controls.Add(new Label { Text = "N. Colori:", Location = new Point(12, 46), Size = new Size(95, 20) });
        _txtColors.Text = _config.Colors;
        _txtColors.Location = new Point(112, 43);
        _txtColors.Size = new Size(150, 23);
        tabBot.Controls.Add(_txtColors);

        tabBot.Controls.Add(new Label { Text = "Velocità:", Location = new Point(12, 76), Size = new Size(95, 20) });
        _cmbSpeed.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSpeed.Items.AddRange(new object[]
        {
            "0.50x (Lento)", "0.75x", "1.0x (Originale)", "1.25x", "1.50x", "2.0x", "3.0x (Max)"
        });
        _cmbSpeed.SelectedItem = _cmbSpeed.Items.Contains(_config.Speed) ? _config.Speed : "1.0x (Originale)";
        _cmbSpeed.Location = new Point(112, 73);
        _cmbSpeed.Size = new Size(150, 23);
        tabBot.Controls.Add(_cmbSpeed);

        tabBot.Controls.Add(new Label { Text = "Cambio Colore:", Location = new Point(12, 106), Size = new Size(95, 20) });
        _cmbColorSwitch.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbColorSwitch.Items.AddRange(new object[]
        {
            "Auto (Gioco)", "Rotellina Giù", "Rotellina Su", "Freccia Destra"
        });
        _cmbColorSwitch.SelectedItem = _cmbColorSwitch.Items.Contains(_config.ColorSwitch) ? _config.ColorSwitch : "Auto (Gioco)";
        _cmbColorSwitch.Location = new Point(112, 103);
        _cmbColorSwitch.Size = new Size(150, 23);
        tabBot.Controls.Add(_cmbColorSwitch);

        var btnAutoCalib = new Button
        {
            Text = "🤖 AutoCalibra CV (F5)",
            Location = new Point(12, 136),
            Size = new Size(160, 29),
            UseVisualStyleBackColor = true
        };
        btnAutoCalib.Click += (_, _) => RunAutoCalibrate(hideWindow: true);
        tabBot.Controls.Add(btnAutoCalib);

        var btnReset = new Button
        {
            Text = "🔄 Reset",
            Location = new Point(178, 136),
            Size = new Size(84, 29),
            UseVisualStyleBackColor = true
        };
        btnReset.Click += (_, _) => ResetCalibration();
        tabBot.Controls.Add(btnReset);

        _lblCalibStatus.Text = "⚠️ Non calibrato (premi F5 o Avvia)";
        _lblCalibStatus.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        _lblCalibStatus.ForeColor = Color.FromArgb(60, 60, 60);
        _lblCalibStatus.Location = new Point(12, 171);
        _lblCalibStatus.Size = new Size(252, 17);
        tabBot.Controls.Add(_lblCalibStatus);

        _lblPos1.Text = "Cella 1 (↖):   calcolo automatico CV";
        _lblPos1.Font = new Font("Segoe UI", 8f);
        _lblPos1.ForeColor = Color.DimGray;
        _lblPos1.Location = new Point(12, 189);
        _lblPos1.Size = new Size(252, 16);
        tabBot.Controls.Add(_lblPos1);

        _lblPos2.Text = "Cella Fine (↘): calcolo automatico CV";
        _lblPos2.Font = new Font("Segoe UI", 8f);
        _lblPos2.ForeColor = Color.DimGray;
        _lblPos2.Location = new Point(12, 205);
        _lblPos2.Size = new Size(252, 16);
        tabBot.Controls.Add(_lblPos2);

        var btnStartStop = new Button
        {
            Text = "▶  AVVIA  (Nasconde GUI e Colora)",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Location = new Point(12, 226),
            Size = new Size(250, 34),
            UseVisualStyleBackColor = true
        };
        btnStartStop.Click += (_, _) => ToggleStartStop();
        tabBot.Controls.Add(btnStartStop);

        _progressBar.Location = new Point(12, 267);
        _progressBar.Size = new Size(250, 11);
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        tabBot.Controls.Add(_progressBar);

        _lblProgress.Text = "F4 mostra/nasconde  •  ESC stop emergenza";
        _lblProgress.Font = new Font("Segoe UI", 8f);
        _lblProgress.ForeColor = Color.Gray;
        _lblProgress.TextAlign = ContentAlignment.MiddleCenter;
        _lblProgress.Location = new Point(12, 282);
        _lblProgress.Size = new Size(250, 18);
        tabBot.Controls.Add(_lblProgress);

        // ── TAB 2: TASTI ──────────────────────────────────────────────────────
        tabKeys.Controls.Add(new Label { Text = "AutoCalibra:", Location = new Point(12, 22), Size = new Size(95, 20) });
        _txtHKAuto.Text = _config.HK_Auto;
        _txtHKAuto.Location = new Point(112, 19);
        _txtHKAuto.Size = new Size(150, 23);
        tabKeys.Controls.Add(_txtHKAuto);

        tabKeys.Controls.Add(new Label { Text = "Reset Cal.:", Location = new Point(12, 58), Size = new Size(95, 20) });
        _txtHKReset.Text = _config.HK_Reset;
        _txtHKReset.Location = new Point(112, 55);
        _txtHKReset.Size = new Size(150, 23);
        tabKeys.Controls.Add(_txtHKReset);

        tabKeys.Controls.Add(new Label { Text = "Avvia/Stop:", Location = new Point(12, 94), Size = new Size(95, 20) });
        _txtHKStart.Text = _config.HK_Start;
        _txtHKStart.Location = new Point(112, 91);
        _txtHKStart.Size = new Size(150, 23);
        tabKeys.Controls.Add(_txtHKStart);

        var btnSaveKeys = new Button
        {
            Text = "💾  SALVA E APPLICA TASTI",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Location = new Point(12, 136),
            Size = new Size(250, 32),
            UseVisualStyleBackColor = true
        };
        btnSaveKeys.Click += (_, _) => SaveAndApplyHotkeys();
        tabKeys.Controls.Add(btnSaveKeys);

        var lblTips = new Label
        {
            Text = "💡 All'avvio o con AutoCalibra la finestra\n" +
                   "   si nasconde da sola per mostrare il gioco.\n\n" +
                   "💡 Il motore CV riconosce qualsiasi sagoma\n" +
                   "   (es. forma di cane, isole, buchi) e recupera\n" +
                   "   in automatico eventuali pixel mancati.\n\n" +
                   "💡 Premi F4 per riaprire questo pannello.",
            Font = new Font("Segoe UI", 8f),
            ForeColor = Color.DimGray,
            Location = new Point(12, 180),
            Size = new Size(252, 118)
        };
        tabKeys.Controls.Add(lblTips);

        tabs.TabPages.Add(tabBot);
        tabs.TabPages.Add(tabKeys);
        Controls.Add(tabs);
    }

    private void SyncConfigFromUi()
    {
        _config.Grid        = _txtGrid.Text.Trim();
        _config.Colors      = _txtColors.Text.Trim();
        _config.Speed       = _cmbSpeed.SelectedItem?.ToString() ?? "1.0x (Originale)";
        _config.ColorSwitch = _cmbColorSwitch.SelectedItem?.ToString() ?? "Auto (Gioco)";
        _config.HK_Auto     = string.IsNullOrWhiteSpace(_txtHKAuto.Text)  ? "F5" : _txtHKAuto.Text.Trim();
        _config.HK_Reset    = string.IsNullOrWhiteSpace(_txtHKReset.Text) ? "F3" : _txtHKReset.Text.Trim();
        _config.HK_Start    = string.IsNullOrWhiteSpace(_txtHKStart.Text) ? "Z"  : _txtHKStart.Text.Trim();
    }

    private void RegisterAllHotkeys()
    {
        UnregisterAllHotkeys();
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_TOGGLE_GUI, 0, (uint)Keys.F4);
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_EMERGENCY,  0, (uint)Keys.Escape);

        Keys kAuto  = AppConfig.ParseKey(_config.HK_Auto,  Keys.F5);
        Keys kReset = AppConfig.ParseKey(_config.HK_Reset, Keys.F3);
        Keys kStart = AppConfig.ParseKey(_config.HK_Start, Keys.Z);

        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_AUTOCALIB, 0, (uint)kAuto);
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_RESET,     0, (uint)kReset);
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_STARTSTOP, 0, (uint)kStart);
    }

    private void UnregisterAllHotkeys()
    {
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_TOGGLE_GUI);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_EMERGENCY);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_AUTOCALIB);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_RESET);
        NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_STARTSTOP);
    }

    private void SaveAndApplyHotkeys()
    {
        SyncConfigFromUi();
        _config.SaveAll();
        RegisterAllHotkeys();
        SystemSounds.Beep.Play();
        _lblProgress.Text = "💾 Impostazioni e tasti salvati!";
    }

    private void ToggleGuiVisibility()
    {
        if (Visible)
        {
            Hide();
        }
        else
        {
            Show();
            BringToFront();
        }
    }

    private void ResetCalibration()
    {
        if (_bot.IsRunning)
            return;

        _currentAnalysis = null;
        _lblCalibStatus.Text = "⚠️ Non calibrato (premi F5 o Avvia)";
        _lblPos1.Text = "Cella 1 (↖):   non calibrato";
        _lblPos2.Text = "Cella Fine (↘): non calibrato";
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
            _lblCalibStatus.Text = "❌ Griglia NxM non valida (es. 100x100)";
            if (!Visible) Show();
            return false;
        }

        // Nasconde subito la finestra di PixelBot così da lasciare visibile solo il gioco
        if (hideWindow && Visible)
        {
            Hide();
        }

        IntPtr gameHwnd = NativeMethods.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            SystemSounds.Hand.Play();
            _lblCalibStatus.Text = "❌ Finestra Coloring Pixels non trovata!";
            if (!Visible) Show();
            return false;
        }

        _lastGameHwnd = gameHwnd;
        NativeMethods.SetForegroundWindow(gameHwnd);
        System.Threading.Thread.Sleep(90);

        if (!VisionEngine.TryAnalyzeCanvas(gameHwnd, cols, rows, out CanvasAnalysisResult? res, out string err) || res == null)
        {
            SystemSounds.Hand.Play();
            _lblCalibStatus.Text = "❌ " + err;
            if (!Visible) Show();
            return false;
        }

        _currentAnalysis = res;
        int totalCells = cols * rows;
        int pctShape = (int)Math.Round(100.0 * res.TotalDrawableCells / Math.Max(1, totalCells));

        _lblCalibStatus.Text = $"✅ CV OK: {res.CanvasScreenBounds.Width}×{res.CanvasScreenBounds.Height}px ({pctShape}% sagoma)";
        _lblPos1.Text = $"Cella 1 (↖):   X={res.FirstCellCenter.X}  Y={res.FirstCellCenter.Y}";
        _lblPos2.Text = $"Cella Fine (↘): X={res.LastCellCenter.X}  Y={res.LastCellCenter.Y}";

        Console.Beep(1200, 90);
        Console.Beep(1600, 140);
        return true;
    }

    private void ToggleStartStop()
    {
        if (_bot.IsRunning)
        {
            _bot.Stop();
            _progressBar.Value = 0;
            _lblProgress.Text = "🛑 Fermato (F4 per mostrare il pannello)";
            Console.Beep(400, 140);
            return;
        }

        SyncConfigFromUi();
        if (!int.TryParse(_config.Colors, out int numColors) || numColors < 1)
        {
            SystemSounds.Hand.Play();
            _lblProgress.Text = "❌ Inserisci un N. Colori valido (>= 1)";
            if (!Visible) Show();
            return;
        }

        _config.SaveSettingsOnly();

        // Nasconde immediatamente la finestra così che si veda solo il gioco
        if (Visible)
        {
            Hide();
        }

        // Esegue sempre una scansione CV fresca della sagoma sul gioco prima di partire
        if (!RunAutoCalibrate(hideWindow: true) || _currentAnalysis == null)
            return;

        Keys startKey = AppConfig.ParseKey(_config.HK_Start, Keys.Z);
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
        _progressBar.Value = Math.Clamp(pct, 0, 100);
        _lblProgress.Text = statusText;
    }

    private void OnBotFinished(string message, bool completed)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnBotFinished(message, completed)));
            return;
        }

        _progressBar.Value = completed ? 100 : 0;
        _lblProgress.Text = message;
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
                        _progressBar.Value = 0;
                        _lblProgress.Text = "🛑 Stop di emergenza (ESC)";
                    }
                    return;
                case HOTKEY_ID_AUTOCALIB:
                    RunAutoCalibrate(hideWindow: true);
                    return;
                case HOTKEY_ID_RESET:
                    ResetCalibration();
                    return;
                case HOTKEY_ID_STARTSTOP:
                    ToggleStartStop();
                    return;
            }
        }
        base.WndProc(ref m);
    }
}
