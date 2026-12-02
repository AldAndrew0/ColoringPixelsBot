using System;
using System.Threading;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Application.Bot;

/// <summary>
/// Motore In-Engine puro a Mouse Libero con Velocità Adattiva Veloce:
/// calibra automaticamente i pixel per frame in base alla dimensione della griglia
/// per completare rapidamente qualsiasi livello senza mai occupare il cursore.
/// </summary>
internal sealed class TargetedBotEngine : IBotEngine
{
    private readonly IGameModService _modService;
    private volatile bool _isRunning;
    private Thread? _workerThread;

    public bool IsRunning => _isRunning;

    public event Action<int, int, string>? ProgressChanged;
    public event Action<string, bool>? Finished;

    public TargetedBotEngine(IGameModService modService)
    {
        _modService = modService;
    }

    public void Stop()
    {
        _modService.StopInEngine();
        _isRunning = false;
    }

    public void Start(bool activeColorOnly)
    {
        if (_isRunning)
        {
            Stop();
            return;
        }

        int pixelsPerFrame = activeColorOnly ? 999999 : ComputeAdaptiveFastBudget();
        if (!_modService.StartInEngine(pixelsPerFrame, activeColorOnly, out string err))
        {
            Finished?.Invoke(err, false);
            return;
        }

        _isRunning = true;
        _workerThread = new Thread(() => RunMonitorLoop(activeColorOnly))
        {
            IsBackground = true
        };
        _workerThread.Start();
    }

    private int ComputeAdaptiveFastBudget()
    {
        if (!_modService.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 100) || state == null)
        {
            if (!_modService.TryReadLiveGameState(out state) || state == null)
                return _modService.ActiveGame == GameTarget.ColoringVoxels ? 60 : 220;
        }

        if (state.Is3DVoxel)
        {
            int totalVolume = Math.Max(1, state.Cols * state.Rows * Math.Max(1, state.TotalLayers));
            return totalVolume switch
            {
                <= 1000  => 24,   // Modelli 3D piccoli: fluido e rapidissimo
                <= 4000  => 55,   // Modelli 3D medi
                <= 15000 => 120,  // Modelli 3D grandi
                <= 45000 => 220,  // Modelli 3D molto grandi
                _        => 380   // Modelli 3D giganti
            };
        }

        int totalCells = Math.Max(1, state.Cols * state.Rows);
        return totalCells switch
        {
            <= 1500  => 65,    // Disegni piccoli: ~0.3-0.5s
            <= 6000  => 180,   // Disegni medi: ~0.6-1s
            <= 20000 => 450,   // Disegni grandi: ~0.8-1.2s
            <= 50000 => 1000,  // Disegni molto grandi: ~1-1.5s
            _        => 2200   // Disegni giganti: ultraveloce e fluido
        };
    }

    private void RunMonitorLoop(bool activeColorOnly)
    {
        try
        {
            Thread.Sleep(150);

            while (_isRunning)
            {
                if (_modService.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 200) && state != null)
                {
                    if (state.RemainingColors <= 0)
                    {
                        _modService.StopInEngine();
                        _isRunning = false;
                        Finished?.Invoke("Completato al 100%", true);
                        return;
                    }

                    int completedColors = Math.Max(0, state.TotalColors - state.RemainingColors);
                    int currentIdx = Math.Min(state.TotalColors, completedColors + 1);
                    string label = state.Is3DVoxel
                        ? (activeColorOnly
                            ? $"L{state.CurrentLayer}/{state.TotalLayers} • Colore #{state.SelectedColorId} ({state.ActiveColorVoxels} vx)"
                            : $"L{state.CurrentLayer}/{state.TotalLayers} • Colore #{state.SelectedColorId} • {currentIdx}/{state.TotalColors}")
                        : (activeColorOnly
                            ? $"Colore #{state.SelectedColorId} ({state.TargetCells.Count} px)"
                            : $"Colore #{state.SelectedColorId} ({state.TargetCells.Count} px) • {currentIdx}/{state.TotalColors}");
                    ProgressChanged?.Invoke(currentIdx, state.TotalColors, label);
                }

                if (!_modService.IsInEngineCommandActive())
                {
                    _isRunning = false;
                    Finished?.Invoke(activeColorOnly ? "Colore completato" : "Completato al 100%", true);
                    return;
                }

                Thread.Sleep(120);
            }
        }
        finally
        {
            if (!_isRunning)
                _modService.StopInEngine();
            _isRunning = false;
        }
    }
}
