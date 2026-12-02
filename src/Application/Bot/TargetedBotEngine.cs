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

        int unitsPerFrame = ComputeAdaptiveBudget(activeColorOnly);
        if (!_modService.StartInEngine(unitsPerFrame, activeColorOnly, out string err))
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

    private int ComputeAdaptiveBudget(bool activeColorOnly)
    {
        if (!_modService.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 100) || state == null)
        {
            if (!_modService.TryReadLiveGameState(out state) || state == null)
            {
                return _modService.ActiveGame switch
                {
                    GameTarget.WooLoop        => activeColorOnly ? 28 : 42,
                    GameTarget.ColoringVoxels => activeColorOnly ? 20 : 32,
                    _                         => activeColorOnly ? 40 : 85
                };
            }
        }

        if (state.IsWooLoop)
        {
            if (activeColorOnly)
                return 28; // ⚡ FILO: scattante ma con orbita e nodo ben visibili attorno a ogni pallina

            return state.TotalColors switch
            {
                <= 6  => 28, // Livelli WooLoop piccoli: scattante e ben visibile
                <= 15 => 42, // Livelli medi
                <= 30 => 62, // Livelli grandi
                _     => 88  // Livelli complessi
            };
        }

        if (state.Is3DVoxel)
        {
            if (activeColorOnly)
                return Math.Clamp(state.ActiveColorVoxels / 22, 5, 110);

            int totalVolume = Math.Max(1, state.Cols * state.Rows * Math.Max(1, state.TotalLayers));
            return totalVolume switch
            {
                <= 1000  => 12,  // Modelli 3D piccoli: costruzione scattante e visibile
                <= 4000  => 28,  // Modelli 3D medi
                <= 15000 => 65,  // Modelli 3D grandi
                <= 45000 => 135, // Modelli 3D molto grandi
                _        => 240  // Modelli 3D giganti
            };
        }

        if (activeColorOnly)
            return Math.Clamp(state.TargetCells.Count / 22, 6, 260);

        int totalCells = Math.Max(1, state.Cols * state.Rows);
        return totalCells switch
        {
            <= 600   => 14,   // Disegni mini: veloce ma ben osservabile (~1.5-2.5s)
            <= 1500  => 28,   // Disegni piccoli (~2-3s)
            <= 6000  => 75,   // Disegni medi (~2.5-3.5s)
            <= 20000 => 190,  // Disegni grandi (~3-4s)
            <= 50000 => 420,  // Disegni molto grandi (~3.5-5s)
            _        => 780   // Disegni giganti: fluido e rapido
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
                    if (state.IsGameOver || state.RemainingColors <= 0)
                    {
                        _modService.StopInEngine();
                        _isRunning = false;
                        Finished?.Invoke("Completato al 100%", true);
                        return;
                    }

                    int completedColors = Math.Max(0, state.TotalColors - state.RemainingColors);
                    int currentIdx = Math.Min(state.TotalColors, completedColors + 1);
                    string label = state.IsWooLoop
                        ? (activeColorOnly
                            ? $"Filo #{state.SelectedColorId} ({state.CurrentStep}/{state.TotalSteps} passi)"
                            : $"Filo #{state.SelectedColorId} • {currentIdx}/{state.TotalColors}")
                        : state.Is3DVoxel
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
                    string doneLabel = activeColorOnly
                        ? (_modService.ActiveGame == GameTarget.WooLoop ? "Filo completato" : "Colore completato")
                        : "Completato al 100%";
                    Finished?.Invoke(doneLabel, true);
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
