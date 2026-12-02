using System;
using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

/// <summary>
/// Contratto MVP tra ModMenuPresenter e MainForm.
/// </summary>
internal interface IModMenuView
{
    IntPtr WindowHandle { get; }
    bool IsWindowVisible { get; }
    bool IsRecordingKey { get; }

    event Action? ViewShown;
    event Action? ViewClosing;
    event Action? ToggleNoErrorsRequested;
    event Action? ToggleHighlighterRequested;
    event Action<int>? BrushRadiusChanged;
    event Action<int>? HighlightStyleChanged;
    event Action<int>? SeasonalOverrideChanged;
    event Action? FocusMissingPixelRequested;
    event Action? CompleteActiveColorRequested;
    event Action? AutoCalibrateRequested;
    event Action? ResetCalibrationRequested;
    event Action? StartStopRequested;
    event Action? SaveHotkeysRequested;
    event Action? ToggleVisibilityRequested;

    void LoadSettings(AppSettings settings);
    AppSettings ReadHotkeysFromView(AppSettings current);
    void SetModStates(ModStates states);
    void SetBrushRadius(int radius);
    void SetHighlightStyle(int style);
    void SetSeasonalOverride(int seasonalCode);
    void SetTelemetry(string grid, string colors, string pixel);
    void SetCalibrationStatus(string text, bool isReady);
    void SetFooterText(string text);
    void SetProgress(int percent);
    void SetRunningState(bool isRunning);
    void ShowModMenuTab();
    void ShowAppWindow();
    void HideAppWindow();
    void InvokeOnUiThread(Action action);
}
