using System;
using System.Drawing;
using System.Globalization;
using System.Threading;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;
using PixelBot.Infrastructure.Platform;

namespace PixelBot.Application.Presenters;

/// <summary>
/// Presenter MVP principale: coordina View, BotEngine, GameModService, Config, Audio, Hotkey e Single-Instance.
/// </summary>
internal sealed class ModMenuPresenter : IDisposable
{
    private readonly IModMenuView _view;
    private readonly IBotEngine _bot;
    private readonly IGameModService _modService;
    private readonly IConfigStore _configStore;
    private readonly IInputService _input;
    private readonly ISoundService _sound;
    private readonly SingleInstanceService _singleInstance;
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly System.Windows.Forms.Timer _liveSyncTimer;

    private AppSettings _settings;
    private ModStates _modStates;
    private LiveGameState? _lastState;
    private IntPtr _lastGameHwnd = IntPtr.Zero;
    private bool _hookReady;
    private volatile bool _isClosing;

    public ModMenuPresenter(
        IModMenuView view,
        IBotEngine bot,
        IGameModService modService,
        IConfigStore configStore,
        IInputService input,
        ISoundService sound,
        SingleInstanceService singleInstance)
    {
        _view = view;
        _bot = bot;
        _modService = modService;
        _configStore = configStore;
        _input = input;
        _sound = sound;
        _singleInstance = singleInstance;

        _settings = _configStore.Load();
        _modStates = _modService.GetCurrentModStates();
        _hookReady = _modService.EnsureHookPreinstalledSilently(out _);

        _keyboardHook = new GlobalKeyboardHook(
            input: _input,
            canProcess: () => !_view.IsRecordingKey && !_isClosing,
            isWindowVisible: () => _view.IsWindowVisible,
            isBotRunning: () => _bot.IsRunning,
            getBotHandle: () => _view.WindowHandle,
            getCachedGameHwnd: () => _lastGameHwnd,
            onHotkey: HandleHotkey);
        _keyboardHook.UpdateBindings(_settings);

        _liveSyncTimer = new System.Windows.Forms.Timer { Interval = 600 };
        _liveSyncTimer.Tick += (_, _) => OnLiveSyncTick();

        WireEvents();
        InitializeView();
    }

    private void WireEvents()
    {
        _view.ViewShown                    += OnViewShown;
        _view.ViewClosing                  += OnViewClosing;
        _view.ToggleNoErrorsRequested      += OnToggleNoErrors;
        _view.ToggleHighlighterRequested   += OnToggleHighlighter;
        _view.BrushRadiusChanged           += OnBrushRadiusChanged;
        _view.HighlightStyleChanged        += OnHighlightStyleChanged;
        _view.FocusMissingPixelRequested   += OnFocusMissingPixel;
        _view.CompleteActiveColorRequested += OnCompleteActiveColor;
        _view.AutoCalibrateRequested       += () => RunAutoCalibrate(hideWindow: true);
        _view.ResetCalibrationRequested    += OnResetCalibration;
        _view.StartStopRequested           += OnToggleStartStop;
        _view.SaveHotkeysRequested         += OnSaveHotkeys;
        _view.ToggleVisibilityRequested    += OnToggleVisibility;

        _bot.ProgressChanged += OnBotProgressChanged;
        _bot.Finished        += OnBotFinished;
    }

    private void InitializeView()
    {
        _view.LoadSettings(_settings);
        _view.SetModStates(_modStates);
        _view.SetBrushRadius(_modService.GetBrushRadius());
        _view.SetHighlightStyle(_modService.GetHighlightStyle());
        UpdateFooterText();
        RefreshLiveTelemetry(requestFresh: false);

        _singleInstance.StartWakeupListener(() =>
        {
            if (!_isClosing)
                _view.InvokeOnUiThread(_view.ShowAppWindow);
        });

        _liveSyncTimer.Start();
    }

    private void OnViewShown()
    {
        _keyboardHook.Install();
    }

    private void OnViewClosing()
    {
        _isClosing = true;
        _liveSyncTimer.Stop();
        _bot.Stop();
        _keyboardHook.Dispose();
    }

    private void HandleHotkey(HotkeyAction action)
    {
        _view.InvokeOnUiThread(() =>
        {
            switch (action)
            {
                case HotkeyAction.EmergencyStop:
                    _bot.Stop();
                    _view.SetProgress(0);
                    _view.SetRunningState(false);
                    _view.SetFooterText("Stop di emergenza (ESC)");
                    _sound.PlayStop();
                    _view.ShowAppWindow();
                    break;
                case HotkeyAction.ToggleVisibility:
                    OnToggleVisibility();
                    break;
                case HotkeyAction.ToggleStartStop:
                    OnToggleStartStop();
                    break;
                case HotkeyAction.AutoCalibrate:
                    RunAutoCalibrate(hideWindow: true);
                    break;
                case HotkeyAction.ResetCalibration:
                    OnResetCalibration();
                    break;
            }
        });
    }

    private void OnLiveSyncTick()
    {
        if (_bot.IsRunning)
            return;

        if (!_hookReady)
        {
            _hookReady = _modService.EnsureHookPreinstalledSilently(out string hookStatus);
            if (_hookReady && !string.IsNullOrEmpty(hookStatus))
                _view.SetFooterText(hookStatus);
        }

        RefreshLiveTelemetry(requestFresh: false);
    }

    private bool RefreshLiveTelemetry(bool requestFresh)
    {
        LiveGameState? state;
        bool ok = requestFresh
            ? _modService.RequestAndReadLiveState(out state, timeoutMs: 200)
            : _modService.TryReadLiveGameState(out state);

        if (!ok || state == null)
            return false;

        _lastState = state;
        string gridText   = $"{state.Cols}×{state.Rows}";
        string colorsText = $"{state.RemainingColors}/{state.TotalColors}";

        IntPtr gameHwnd = _input.FindGameWindow();
        if (gameHwnd != IntPtr.Zero && _input.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
        {
            _lastGameHwnd = gameHwnd;
            double pw = state.GetPixelSquareWidth(clientRect);
            _view.SetTelemetry(gridText, colorsText, $"{pw.ToString("0.0", CultureInfo.InvariantCulture)}px");
            string status = state.SelectedColorId > 0
                ? $"Colore #{state.SelectedColorId} • {state.TargetCells.Count} pixel"
                : $"Livello {state.Cols}×{state.Rows}";
            _view.SetCalibrationStatus(status, isReady: true);
        }
        else
        {
            _view.SetTelemetry(gridText, colorsText, "auto");
            _view.SetCalibrationStatus($"Livello {state.Cols}×{state.Rows}", isReady: true);
        }

        return true;
    }

    private void OnToggleNoErrors()
    {
        _modStates = _modStates with { NoErrorsEnabled = !_modStates.NoErrorsEnabled };
        ApplyInGameMods();
    }

    private void OnToggleHighlighter()
    {
        _modStates = _modStates with { HighlighterEnabled = !_modStates.HighlighterEnabled };
        ApplyInGameMods();
    }

    private void OnBrushRadiusChanged(int radius)
    {
        if (_modService.SetBrushRadius(radius, out string msg))
            _sound.PlayClick();
        else
            _sound.PlayStop();

        _view.SetFooterText(msg);
    }

    private void OnHighlightStyleChanged(int style)
    {
        if (_modService.SetHighlightStyle(style, out string msg))
            _sound.PlayClick();
        else
            _sound.PlayStop();

        _view.SetFooterText(msg);
    }

    private void OnFocusMissingPixel()
    {
        if (_modService.FocusMissingPixel(out string msg))
            _sound.PlayClick();
        else
            _sound.PlayStop();

        _view.SetFooterText(msg);
    }

    private void ApplyInGameMods()
    {
        _view.SetModStates(_modStates);
        if (_modService.SetModStates(_modStates, out string msg))
            _sound.PlayClick();
        else
            _sound.PlayStop();

        _view.SetFooterText(msg);
    }

    private void OnToggleVisibility()
    {
        if (_view.IsRecordingKey)
            return;

        if (_view.IsWindowVisible)
        {
            _view.HideAppWindow();
        }
        else
        {
            _view.ShowAppWindow();
            RefreshLiveTelemetry(requestFresh: false);
        }
    }

    private void OnSaveHotkeys()
    {
        _settings.EngineMode = AppSettings.NormalizeEngineMode(_view.SelectedEngineMode);
        _settings.Speed      = AppSettings.NormalizeSpeed(_view.SelectedSpeed);
        _settings = _view.ReadHotkeysFromView(_settings);
        _configStore.SaveAll(_settings);
        _keyboardHook.UpdateBindings(_settings);
        UpdateFooterText();
        _sound.PlayClick();
        _view.ShowModMenuTab();
    }

    private void OnResetCalibration()
    {
        if (_bot.IsRunning || !_view.IsWindowVisible)
            return;

        _lastState = null;
        _view.SetTelemetry("—", "—", "—");
        _view.SetCalibrationStatus("Calibrazione resettata", isReady: false);
        _sound.PlayClick();
    }

    private bool RunAutoCalibrate(bool hideWindow)
    {
        if (_bot.IsRunning)
            return false;

        _settings.Speed = AppSettings.NormalizeSpeed(_view.SelectedSpeed);

        IntPtr gameHwnd = _input.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            _sound.PlayStop();
            _view.SetCalibrationStatus("Coloring Pixels non aperto", isReady: false);
            _view.ShowAppWindow();
            return false;
        }

        _lastGameHwnd = gameHwnd;
        // Trasferisci il focus al gioco PRIMA di nascondere PixelBot (evita blocco AllowSetForegroundWindow)
        _input.ActivateWindow(gameHwnd);
        if (hideWindow && _view.IsWindowVisible)
            _view.HideAppWindow();

        Thread.Sleep(70);

        if (!RefreshLiveTelemetry(requestFresh: true) || _lastState == null)
        {
            _sound.PlayStop();
            _view.SetCalibrationStatus("Apri un disegno nel gioco", isReady: false);
            _view.ShowAppWindow();
            return false;
        }

        _sound.PlayReady();
        return true;
    }

    private void OnCompleteActiveColor()
    {
        if (_bot.IsRunning)
            return;

        IntPtr gameHwnd = _input.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            _sound.PlayStop();
            _view.SetFooterText("Apri Coloring Pixels prima");
            return;
        }

        _lastGameHwnd = gameHwnd;
        _view.SetRunningState(true);
        _bot.StartInEngine("Istantaneo", activeColorOnly: true);
    }

    private void OnToggleStartStop()
    {
        if (_view.IsRecordingKey)
            return;

        if (_bot.IsRunning)
        {
            _bot.Stop();
            _view.SetProgress(0);
            _view.SetRunningState(false);
            _view.SetFooterText("Fermato");
            _sound.PlayStop();
            _view.ShowAppWindow();
            return;
        }

        _settings.EngineMode = AppSettings.NormalizeEngineMode(_view.SelectedEngineMode);
        _settings.Speed      = AppSettings.NormalizeSpeed(_view.SelectedSpeed);
        _configStore.SaveSpeed(_settings);

        IntPtr gameHwnd = _input.FindGameWindow();
        if (gameHwnd == IntPtr.Zero)
        {
            _sound.PlayStop();
            _view.SetFooterText("Apri Coloring Pixels prima di avviare");
            _view.ShowAppWindow();
            return;
        }

        _lastGameHwnd = gameHwnd;

        if (_settings.EngineMode == "In-Engine")
        {
            // Motore In-Engine: mouse completamente libero, resta visibile il progresso live!
            _view.SetRunningState(true);
            _bot.StartInEngine(_settings.Speed, activeColorOnly: false);
            return;
        }

        // Modalità Cursore (Sniper): trasferisci il focus a Coloring Pixels PRIMA di nascondere PixelBot
        _input.ActivateWindow(gameHwnd);
        if (_view.IsWindowVisible)
            _view.HideAppWindow();

        _view.SetRunningState(true);
        _bot.StartTargeted(_lastGameHwnd, _settings.Speed);
    }

    private void OnBotProgressChanged(int currentColor, int totalColors, string statusText)
    {
        _view.InvokeOnUiThread(() =>
        {
            int pct = (int)Math.Round(((double)(currentColor - 1) / Math.Max(1, totalColors)) * 100.0);
            _view.SetProgress(pct);
            _view.SetFooterText(statusText);
        });
    }

    private void OnBotFinished(string message, bool completed)
    {
        _view.InvokeOnUiThread(() =>
        {
            _view.SetRunningState(false);
            _view.SetProgress(completed ? 100 : 0);
            _view.SetFooterText(completed ? "Completato al 100%" : message);

            if (completed)
                _sound.PlayComplete();
            else
                _sound.PlayStop();

            _view.ShowAppWindow();
            RefreshLiveTelemetry(requestFresh: false);
        });
    }

    private void UpdateFooterText()
    {
        _view.SetFooterText($"{_settings.HK_Start} Avvia  •  {_settings.HK_ToggleGui} Nascondi  •  ESC Stop");
    }

    public void Dispose()
    {
        _liveSyncTimer.Dispose();
        _keyboardHook.Dispose();
    }
}
