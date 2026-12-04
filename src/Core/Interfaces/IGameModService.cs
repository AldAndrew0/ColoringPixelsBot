using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

internal interface IGameModService
{
    GameTarget ActiveGame { get; }
    void SetActiveGame(GameTarget target);
    bool IsGameInstalled(GameTarget target);
    bool IsGameRunning(GameTarget target);
    GameTarget? DetectRunningGame();

    ModStates GetCurrentModStates();
    bool EnsureHookPreinstalledSilently(out string status);
    bool SetModStates(ModStates states, out string statusMessage);
    bool TryReadLiveGameState(out LiveGameState? state);
    bool RequestAndReadLiveState(out LiveGameState? state, int timeoutMs = 180);

    bool IsInEngineReady();
    bool StartInEngine(int pixelsPerFrame, bool activeColorOnly, out string statusMessage);
    void StopInEngine();
    bool IsInEngineCommandActive();

    int GetBrushRadius();
    bool SetBrushRadius(int radius, out string statusMessage);
    int GetHighlightStyle();
    bool SetHighlightStyle(int style, out string statusMessage);
    int GetSeasonalOverride();
    bool SetSeasonalOverride(int seasonalCode, out string statusMessage);
    bool FocusMissingPixel(out string statusMessage);
}
