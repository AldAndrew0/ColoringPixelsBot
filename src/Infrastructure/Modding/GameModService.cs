using System;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Facciata unica multi-gioco per il modding live di Coloring Pixels, Coloring Voxels e WooLoop,
/// senza mai chiudere forzatamente i processi di gioco.
/// </summary>
internal sealed class GameModService : IGameModService
{
    private readonly SteamGameLocator _locator;
    private readonly GameStateIpcBridge _ipc;
    private readonly AssemblyIlPatcher _pixelsPatcher;
    private readonly VoxelsIlPatcher _voxelsPatcher;
    private readonly WooLoopIlPatcher _woolPatcher;

    private GameTarget _activeGame;

    public GameTarget ActiveGame => _activeGame;

    public GameModService(
        SteamGameLocator locator,
        GameStateIpcBridge ipc,
        AssemblyIlPatcher pixelsPatcher,
        VoxelsIlPatcher voxelsPatcher,
        WooLoopIlPatcher woolPatcher)
    {
        _locator = locator;
        _ipc = ipc;
        _pixelsPatcher = pixelsPatcher;
        _voxelsPatcher = voxelsPatcher;
        _woolPatcher = woolPatcher;

        GameTarget? running = _locator.DetectRunningGame();
        if (running.HasValue)
            _activeGame = running.Value;
        else if (!string.IsNullOrEmpty(_locator.FindManagedDirectory(GameTarget.ColoringPixels)))
            _activeGame = GameTarget.ColoringPixels;
        else if (!string.IsNullOrEmpty(_locator.FindManagedDirectory(GameTarget.ColoringVoxels)))
            _activeGame = GameTarget.ColoringVoxels;
        else if (!string.IsNullOrEmpty(_locator.FindManagedDirectory(GameTarget.WooLoop)))
            _activeGame = GameTarget.WooLoop;
        else
            _activeGame = GameTarget.ColoringPixels;
    }

    public void SetActiveGame(GameTarget target) => _activeGame = target;

    public bool IsGameInstalled(GameTarget target) => !string.IsNullOrEmpty(_locator.FindManagedDirectory(target));

    public bool IsGameRunning(GameTarget target) => _locator.IsGameRunning(target);

    public GameTarget? DetectRunningGame() => _locator.DetectRunningGame();

    private string? GetActiveManagedDir() => _locator.FindManagedDirectory(_activeGame);

    private bool IsActiveHookReady(string managedDir) => IsTargetHookReady(_activeGame, managedDir);

    private bool IsTargetHookReady(GameTarget target, string managedDir) => target switch
    {
        GameTarget.ColoringVoxels => _voxelsPatcher.IsHookInstalled(managedDir),
        GameTarget.WooLoop        => _woolPatcher.IsHookInstalled(managedDir),
        _                         => _pixelsPatcher.IsHookV4Installed(managedDir)
    };

    private bool InstallActiveHook(string managedDir, out string err) => InstallTargetHook(_activeGame, managedDir, out err);

    private bool InstallTargetHook(GameTarget target, string managedDir, out string err) => target switch
    {
        GameTarget.ColoringVoxels => _voxelsPatcher.InstallOrUpgradeIlHook(managedDir, out err),
        GameTarget.WooLoop        => _woolPatcher.InstallOrUpgradeIlHook(managedDir, out err),
        _                         => _pixelsPatcher.InstallOrUpgradeIlHook(managedDir, out err)
    };

    public ModStates GetCurrentModStates()
    {
        return _ipc.ReadModFlags(GetActiveManagedDir());
    }

    public bool TryReadLiveGameState(out LiveGameState? state)
    {
        state = null;
        string? managedDir = GetActiveManagedDir();
        return !string.IsNullOrEmpty(managedDir) && _ipc.TryReadLiveGameState(managedDir, out state);
    }

    public bool RequestAndReadLiveState(out LiveGameState? state, int timeoutMs = 180)
    {
        state = null;
        string? managedDir = GetActiveManagedDir();
        return !string.IsNullOrEmpty(managedDir) && _ipc.RequestAndReadLiveState(managedDir, out state, timeoutMs);
    }

    public bool EnsureHookPreinstalledSilently(out string status)
    {
        status = string.Empty;

        // Pre-installa silenziosamente l'hook anche sugli altri giochi installati e chiusi
        GameTarget[] allTargets = { GameTarget.ColoringPixels, GameTarget.ColoringVoxels, GameTarget.WooLoop };
        foreach (GameTarget target in allTargets)
        {
            if (target != _activeGame)
                TryPreinstallTargetSilently(target, out _);
        }

        return TryPreinstallTargetSilently(_activeGame, out status);
    }

    private bool TryPreinstallTargetSilently(GameTarget target, out string status)
    {
        status = string.Empty;
        string? managedDir = _locator.FindManagedDirectory(target);
        if (string.IsNullOrEmpty(managedDir))
            return false;

        if (IsTargetHookReady(target, managedDir))
            return true;

        if (_locator.IsGameRunning(target))
        {
            status = $"Riavvia {target.DisplayName()} 1 volta per attivare";
            return false;
        }

        if (InstallTargetHook(target, managedDir, out string err))
        {
            status = $"{target.ShortBadge()} pronto";
            return true;
        }

        status = "Errore pre-patch: " + err;
        return false;
    }

    public bool IsInEngineReady()
    {
        string? managedDir = GetActiveManagedDir();
        return !string.IsNullOrEmpty(managedDir) && IsActiveHookReady(managedDir);
    }

    public bool StartInEngine(int pixelsPerFrame, bool activeColorOnly, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        if (!IsActiveHookReady(managedDir))
        {
            if (!_locator.IsGameRunning(_activeGame) && InstallActiveHook(managedDir, out _))
            {
                statusMessage = $"Hook aggiornato: avvia {_activeGame.DisplayName()}";
                return false;
            }
            statusMessage = $"Riavvia {_activeGame.DisplayName()} 1 volta";
            return false;
        }

        try
        {
            _ipc.WriteEngineCommand(managedDir, pixelsPerFrame, activeColorOnly);
            return true;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore avvio In-Engine: " + ex.Message;
            return false;
        }
    }

    public void StopInEngine()
    {
        string? managedDir = GetActiveManagedDir();
        if (!string.IsNullOrEmpty(managedDir))
            _ipc.ClearEngineCommand(managedDir);
    }

    public bool IsInEngineCommandActive()
    {
        string? managedDir = GetActiveManagedDir();
        return !string.IsNullOrEmpty(managedDir) && _ipc.IsEngineCommandActive(managedDir);
    }

    public int GetBrushRadius()
    {
        return _ipc.ReadBrushRadius(GetActiveManagedDir());
    }

    public int GetHighlightStyle()
    {
        return _ipc.ReadHighlightStyle(GetActiveManagedDir());
    }

    public int GetSeasonalOverride()
    {
        int raw = _ipc.ReadSeasonalOverride(GetActiveManagedDir());
        if (_activeGame == GameTarget.ColoringVoxels)
        {
            // Mappa Voxels SeasonalEvent (5=Pasqua, 6=Founders) -> UI unificata (6=Pasqua, 7=Founders)
            return raw switch
            {
                5 => 6,
                6 => 7,
                _ => raw
            };
        }
        if (_activeGame == GameTarget.WooLoop)
        {
            // Mappa WooLoop EventName (1=Christmas, 2=Valentines, 3=LuckyFete, 4=Eggstravaganza, 5=HauntedHarvest, 6=Founders) -> UI unificata
            return raw switch
            {
                1 => 2,
                2 => 3,
                3 => 4,
                4 => 6,
                5 => 1,
                6 => 7,
                _ => raw
            };
        }
        return raw;
    }

    public bool SetSeasonalOverride(int seasonalCode, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        try
        {
            int uiCode = Math.Clamp(seasonalCode, -1, 7);
            int fileCode = uiCode;
            if (_activeGame == GameTarget.ColoringVoxels)
            {
                fileCode = uiCode switch
                {
                    5 => -1, // Diwali non esiste in Coloring Voxels -> Auto
                    6 => 5,  // Eggstravaganza
                    7 => 6,  // FoundersFestival
                    _ => uiCode
                };
            }
            else if (_activeGame == GameTarget.WooLoop)
            {
                fileCode = uiCode switch
                {
                    1 => 5,  // HauntedHarvest
                    2 => 1,  // Christmas
                    3 => 2,  // Valentines
                    4 => 3,  // LuckyFete
                    5 => -1, // Diwali non esiste in WooLoop -> Auto
                    6 => 4,  // Eggstravaganza
                    7 => 6,  // FoundersFestival
                    _ => uiCode
                };
            }

            _ipc.WriteSeasonalOverride(managedDir, fileCode);

            string label = uiCode switch
            {
                0 => "Nessuno",
                1 => "Halloween",
                2 => "Natale",
                3 => "S. Valentino",
                4 => "S. Patrizio",
                5 => _activeGame == GameTarget.ColoringPixels ? "Diwali" : "Auto",
                6 => "Pasqua",
                7 => "Founders",
                _ => "Auto"
            };

            if (IsActiveHookReady(managedDir))
            {
                statusMessage = _activeGame != GameTarget.ColoringPixels
                    ? $"Evento live: {label}"
                    : $"Evento: {label} (al prox livello)";
                return true;
            }

            if (_locator.IsGameRunning(_activeGame))
            {
                statusMessage = $"Evento {label} salvato (riavvia 1 volta)";
                return true;
            }

            if (InstallActiveHook(managedDir, out string err))
            {
                statusMessage = $"Evento {label} pronto";
                return true;
            }

            statusMessage = "Errore patch DLL: " + err;
            return false;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore evento: " + ex.Message;
            return false;
        }
    }

    public bool SetHighlightStyle(int style, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        try
        {
            int clamped = Math.Clamp(style, 0, 5);
            _ipc.WriteHighlightStyle(managedDir, clamped);

            string label = clamped switch
            {
                1 => "Ciano",
                2 => "Magenta",
                3 => "Lime",
                4 => "Viola",
                5 => "Anteprima",
                _ => "Grigio"
            };
            if (IsActiveHookReady(managedDir))
            {
                statusMessage = $"Evidenzia: {label}";
                return true;
            }

            if (_locator.IsGameRunning(_activeGame))
            {
                statusMessage = $"Salvato ({label}) — riavvia 1 volta";
                return true;
            }

            if (InstallActiveHook(managedDir, out string err))
            {
                statusMessage = $"Evidenzia {label} pronto";
                return true;
            }

            statusMessage = "Errore patch DLL: " + err;
            return false;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore evidenzia: " + ex.Message;
            return false;
        }
    }

    public bool SetBrushRadius(int radius, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        try
        {
            int clamped = Math.Clamp(radius, 0, 2);
            _ipc.WriteBrushRadius(managedDir, clamped);

            string label = clamped switch { 1 => "3×3", 2 => "5×5", _ => "1×1" };
            if (IsActiveHookReady(managedDir))
            {
                statusMessage = $"Pennello {label} attivo live";
                return true;
            }

            if (_locator.IsGameRunning(_activeGame))
            {
                statusMessage = $"Pennello {label} salvato (riavvia 1 volta)";
                return true;
            }

            if (InstallActiveHook(managedDir, out string err))
            {
                statusMessage = $"Pennello {label} pronto";
                return true;
            }

            statusMessage = "Errore patch DLL: " + err;
            return false;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore pennello: " + ex.Message;
            return false;
        }
    }

    public bool FocusMissingPixel(out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        if (!IsActiveHookReady(managedDir))
        {
            statusMessage = $"Riavvia {_activeGame.DisplayName()} 1 volta per Trova";
            return false;
        }

        try
        {
            _ipc.RequestFocusMissingPixel(managedDir);
            statusMessage = _activeGame switch
            {
                GameTarget.ColoringVoxels => "Camera 3D centrata sul voxel",
                GameTarget.WooLoop        => "Camera centrata sul prossimo piolo",
                _                         => "Camera centrata sul pixel"
            };
            return true;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore Trova: " + ex.Message;
            return false;
        }
    }

    public bool SetModStates(ModStates states, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = GetActiveManagedDir();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = $"Cartella {_activeGame.DisplayName()} non trovata";
            return false;
        }

        try
        {
            _ipc.WriteModFlags(managedDir, states);

            if (IsActiveHookReady(managedDir))
            {
                statusMessage = "Mod aggiornata live";
                return true;
            }

            if (_activeGame == GameTarget.ColoringPixels && _pixelsPatcher.IsHookV1Installed(managedDir))
            {
                if (!_locator.IsGameRunning(_activeGame))
                    _pixelsPatcher.InstallOrUpgradeIlHook(managedDir, out _);
                statusMessage = "Mod aggiornata live";
                return true;
            }

            if (_locator.IsGameRunning(_activeGame))
            {
                statusMessage = $"Salvato: riavvia {_activeGame.DisplayName()} 1 volta";
                return true;
            }

            if (!InstallActiveHook(managedDir, out string patchErr))
            {
                statusMessage = "Errore patch DLL: " + patchErr;
                return false;
            }

            statusMessage = $"Mod installata: avvia {_activeGame.DisplayName()}";
            return true;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore Mod: " + ex.Message;
            return false;
        }
    }
}
