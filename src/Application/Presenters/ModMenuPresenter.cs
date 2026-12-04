using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;
using PixelBot.Infrastructure.Platform;

namespace PixelBot.Application.Presenters;

/// <summary>
/// Presenter MVP principale: coordina View, BotEngine In-Engine, GameModService, Config, Audio, Hotkey e Single-Instance.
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
    private readonly HashSet<GameTarget> _knownRunningGames = new();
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
            isBotRunning: () => _bot.IsRunning,
            getBotHandle: () => _view.WindowHandle,
            getCachedGameHwnd: () => _lastGameHwnd,
            onHotkey: HandleHotkey);
        _keyboardHook.UpdateBindings(_settings);

        _liveSyncTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _liveSyncTimer.Tick += (_, _) => OnLiveSyncTick();

        WireEvents();
        InitializeView();
    }

    private void WireEvents()
    {
        _view.ViewShown                    += OnViewShown;
        _view.ViewClosing                  += OnViewClosing;
        _view.GameSelected                 += OnGameSelected;
        _view.ToggleNoErrorsRequested      += OnToggleNoErrors;
        _view.HighlightSwatchChanged       += OnHighlightSwatchChanged;
        _view.BrushRadiusChanged           += OnBrushRadiusChanged;
        _view.SeasonalOverrideChanged      += OnSeasonalOverrideChanged;
        _view.FocusMissingPixelRequested   += OnFocusMissingPixel;
        _view.StartStopRequested           += OnToggleStartStop;
        _view.SaveHotkeysRequested         += OnSaveHotkeys;
        _view.ToggleVisibilityRequested    += OnToggleVisibility;

        _bot.ProgressChanged += OnBotProgressChanged;
        _bot.Finished        += OnBotFinished;
    }

    private void InitializeView()
    {
        foreach (GameTarget target in new[] { GameTarget.ColoringPixels, GameTarget.ColoringVoxels, GameTarget.WooLoop })
        {
            if (_input.FindGameWindow(target) != IntPtr.Zero)
                _knownRunningGames.Add(target);
        }

        _view.LoadSettings(_settings);
        SyncViewToActiveGame();
        UpdateFooterText();
        RefreshLiveTelemetry(requestFresh: false);

        _singleInstance.StartWakeupListener(() =>
        {
            if (!_isClosing)
                _view.InvokeOnUiThread(_view.ShowAppWindow);
        });

        _liveSyncTimer.Start();
    }

    private void SyncViewToActiveGame()
    {
        GameTarget active = _modService.ActiveGame;
        _view.SetActiveGame(active);

        _modStates = _modService.GetCurrentModStates();
        _view.SetModStates(_modStates);
        _view.SetHighlightSelection(_modStates.HighlighterEnabled ? _modService.GetHighlightStyle() : -1);
        _view.SetBrushRadius(_modService.GetBrushRadius());
        _view.SetSeasonalOverride(_modService.GetSeasonalOverride());
    }

    private void SwitchToGame(GameTarget target, bool playSound)
    {
        if (_modService.ActiveGame == target)
            return;

        _modService.SetActiveGame(target);
        _lastState = null;
        _lastGameHwnd = IntPtr.Zero;
        _hookReady = _modService.EnsureHookPreinstalledSilently(out string hookStatus);
        SyncViewToActiveGame();
        RefreshLiveTelemetry(requestFresh: false);

        if (!string.IsNullOrEmpty(hookStatus))
            _view.SetFooterText(hookStatus);
        else
            _view.SetFooterText($"Mod Menu: {target.DisplayName()}");

        if (playSound)
            _sound.PlayClick();
    }

    private void OnGameSelected(GameTarget selected)
    {
        if (_bot.IsRunning)
        {
            _view.SetActiveGame(_modService.ActiveGame);
            return;
        }

        SwitchToGame(selected, playSound: true);
    }

    private void OnViewShown()
    {
        _keyboardHook.Install();
        // Se un gioco è già aperto all'avvio, porta subito davanti il suo Mod Menu
        if (_knownRunningGames.Count > 0)
            _view.ShowAppWindow();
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
            }
        });
    }

    private void OnLiveSyncTick()
    {
        if (_bot.IsRunning)
            return;

        // Auto-rileva l'apertura di un gioco: seleziona subito il suo Mod Menu e porta la finestra davanti
        // (senza sovrascrivere eventuali cambi manuali successivi dal menu a tendina GIOCO).
        GameTarget? newlyLaunched = null;
        foreach (GameTarget target in new[] { GameTarget.WooLoop, GameTarget.ColoringVoxels, GameTarget.ColoringPixels })
        {
            if (!_modService.IsGameRunning(target))
            {
                _knownRunningGames.Remove(target);
                continue;
            }

            if (!_knownRunningGames.Contains(target) && _input.FindGameWindow(target) != IntPtr.Zero)
            {
                _knownRunningGames.Add(target);
                newlyLaunched ??= target;
            }
        }

        if (newlyLaunched.HasValue)
        {
            if (newlyLaunched.Value != _modService.ActiveGame)
                SwitchToGame(newlyLaunched.Value, playSound: false);
            else
                RefreshLiveTelemetry(requestFresh: false);

            _view.ShowAppWindow();
            return;
        }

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
        GameTarget active = _modService.ActiveGame;
        IntPtr gameHwnd = _input.FindGameWindow(active);
        if (gameHwnd == IntPtr.Zero)
        {
            _lastState = null;
            _lastGameHwnd = IntPtr.Zero;
            _view.SetTelemetry("—", "—", "—");
            _view.SetCalibrationStatus($"Apri {active.DisplayName()}", isReady: false);
            return false;
        }

        _lastGameHwnd = gameHwnd;

        LiveGameState? state;
        bool ok = requestFresh
            ? _modService.RequestAndReadLiveState(out state, timeoutMs: 120)
            : _modService.TryReadLiveGameState(out state);

        if (!ok || state == null)
        {
            _lastState = null;
            _view.SetTelemetry("—", "—", "—");
            string waitText = active switch
            {
                GameTarget.ColoringVoxels => "Apri un modello nel gioco",
                GameTarget.WooLoop        => "Apri un livello nel gioco",
                _                         => "Apri un disegno nel gioco"
            };
            _view.SetCalibrationStatus(waitText, isReady: false);
            return false;
        }

        _lastState = state;
        string colorsText = $"{state.RemainingColors}/{state.TotalColors}";

        if (state.IsWooLoop)
        {
            string pinsText  = $"{state.TotalPins}";
            string stepsText = state.TotalSteps > 0 ? $"{state.CurrentStep}/{state.TotalSteps}" : "—";
            _view.SetTelemetry(colorsText, pinsText, stepsText);
            string status = (state.IsGameOver || state.RemainingColors <= 0)
                ? "Completato al 100%"
                : (state.SelectedColorId > 0
                    ? $"Filo #{state.SelectedColorId} • {state.CurrentStep}/{state.TotalSteps} passi"
                    : $"{state.TotalColors} fili • {state.TotalPins} pioli");
            _view.SetCalibrationStatus(status, isReady: true);
            return true;
        }

        if (state.Is3DVoxel)
        {
            string layerText = $"{state.CurrentLayer}/{state.TotalLayers}";
            string voxelText = $"{state.RemainingVoxels}";
            _view.SetTelemetry(layerText, colorsText, voxelText);
            string status = state.SelectedColorId > 0
                ? $"Colore #{state.SelectedColorId} • {state.ActiveColorVoxels} voxel"
                : $"Modello {state.Cols}×{state.TotalLayers}×{state.Rows}";
            _view.SetCalibrationStatus(status, isReady: true);
            return true;
        }

        string gridText = $"{state.Cols}×{state.Rows}";
        if (_input.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
        {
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

    private void OnHighlightSwatchChanged(int swatchCode)
    {
        if (swatchCode < 0)
        {
            _modStates = _modStates with { HighlighterEnabled = false };
            _view.SetModStates(_modStates);
            _view.SetHighlightSelection(-1);
            if (_modService.SetModStates(_modStates, out _))
            {
                _sound.PlayClick();
                _view.SetFooterText("Evidenziatore spento");
            }
            else
            {
                _sound.PlayStop();
                _view.SetFooterText("Errore aggiornamento evidenziatore");
            }
            return;
        }

        bool okStyle = _modService.SetHighlightStyle(swatchCode, out string msg);
        bool okFlag = true;
        if (!_modStates.HighlighterEnabled)
        {
            _modStates = _modStates with { HighlighterEnabled = true };
            _view.SetModStates(_modStates);
            okFlag = _modService.SetModStates(_modStates, out _);
        }

        _view.SetHighlightSelection(swatchCode);
        if (okStyle && okFlag)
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

    private void OnBrushRadiusChanged(int radius)
    {
        if (_modService.SetBrushRadius(radius, out string msg))
            _sound.PlayClick();
        else
            _sound.PlayStop();

        _view.SetFooterText(msg);
    }

    private void OnSeasonalOverrideChanged(int seasonalCode)
    {
        if (_modService.SetSeasonalOverride(seasonalCode, out string msg))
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
        _settings = _view.ReadHotkeysFromView(_settings);
        _configStore.SaveAll(_settings);
        _keyboardHook.UpdateBindings(_settings);
        UpdateFooterText();
        _sound.PlayClick();
        _view.ShowModMenuTab();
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

        GameTarget detected = _modService.ActiveGame;
        IntPtr gameHwnd = _input.FindGameWindow(detected);
        if (gameHwnd == IntPtr.Zero)
            gameHwnd = _input.FindAnyGameWindow(out detected);

        if (gameHwnd == IntPtr.Zero)
        {
            _sound.PlayStop();
            _view.SetFooterText($"Apri {_modService.ActiveGame.DisplayName()} prima");
            _view.ShowAppWindow();
            return;
        }

        if (detected != _modService.ActiveGame)
            SwitchToGame(detected, playSound: false);

        _lastGameHwnd = gameHwnd;
        RefreshLiveTelemetry(requestFresh: true);
        _view.SetRunningState(true);
        _bot.Start(activeColorOnly: false);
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
            _view.SetFooterText(completed && string.IsNullOrEmpty(message) ? "Completato al 100%" : message);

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
