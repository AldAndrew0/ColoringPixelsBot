using System;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Facciata unica per il modding live di Coloring Pixels (zero chiusure forzate del gioco).
/// </summary>
internal sealed class GameModService : IGameModService
{
    private readonly SteamGameLocator _locator;
    private readonly GameStateIpcBridge _ipc;
    private readonly AssemblyIlPatcher _patcher;

    public GameModService(SteamGameLocator locator, GameStateIpcBridge ipc, AssemblyIlPatcher patcher)
    {
        _locator = locator;
        _ipc = ipc;
        _patcher = patcher;
    }

    public ModStates GetCurrentModStates()
    {
        return _ipc.ReadModFlags(_locator.FindManagedDirectory());
    }

    public bool TryReadLiveGameState(out LiveGameState? state)
    {
        state = null;
        string? managedDir = _locator.FindManagedDirectory();
        return !string.IsNullOrEmpty(managedDir) && _ipc.TryReadLiveGameState(managedDir, out state);
    }

    public bool RequestAndReadLiveState(out LiveGameState? state, int timeoutMs = 180)
    {
        state = null;
        string? managedDir = _locator.FindManagedDirectory();
        return !string.IsNullOrEmpty(managedDir) && _ipc.RequestAndReadLiveState(managedDir, out state, timeoutMs);
    }

    public bool EnsureHookPreinstalledSilently(out string status)
    {
        status = string.Empty;
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
            return false;

        if (_patcher.IsHookV4Installed(managedDir))
            return true;

        if (_locator.IsGameRunning())
        {
            status = "Riavvia il gioco 1 volta per attivare In-Engine";
            return false;
        }

        if (_patcher.InstallOrUpgradeIlHook(managedDir, out string err))
        {
            status = "Mod Menu & In-Engine pronti";
            return true;
        }

        status = "Errore pre-patch: " + err;
        return false;
    }

    public bool IsInEngineReady()
    {
        string? managedDir = _locator.FindManagedDirectory();
        return !string.IsNullOrEmpty(managedDir) && _patcher.IsHookV4Installed(managedDir);
    }

    public bool StartInEngine(int pixelsPerFrame, bool activeColorOnly, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella Coloring Pixels non trovata";
            return false;
        }

        if (!_patcher.IsHookV4Installed(managedDir))
        {
            if (!_locator.IsGameRunning() && _patcher.InstallOrUpgradeIlHook(managedDir, out _))
            {
                statusMessage = "Hook aggiornato: avvia il gioco";
                return false;
            }
            statusMessage = "Riavvia il gioco 1 volta per In-Engine";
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
        string? managedDir = _locator.FindManagedDirectory();
        if (!string.IsNullOrEmpty(managedDir))
            _ipc.ClearEngineCommand(managedDir);
    }

    public bool IsInEngineCommandActive()
    {
        string? managedDir = _locator.FindManagedDirectory();
        return !string.IsNullOrEmpty(managedDir) && _ipc.IsEngineCommandActive(managedDir);
    }

    public int GetBrushRadius()
    {
        return _ipc.ReadBrushRadius(_locator.FindManagedDirectory());
    }

    public int GetHighlightStyle()
    {
        return _ipc.ReadHighlightStyle(_locator.FindManagedDirectory());
    }

    public int GetSeasonalOverride()
    {
        return _ipc.ReadSeasonalOverride(_locator.FindManagedDirectory());
    }

    public bool SetSeasonalOverride(int seasonalCode, out string statusMessage)
    {
        statusMessage = string.Empty;
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella Coloring Pixels non trovata";
            return false;
        }

        try
        {
            int clamped = Math.Clamp(seasonalCode, -1, 7);
            _ipc.WriteSeasonalOverride(managedDir, clamped);

            string label = clamped switch
            {
                0 => "Nessuno",
                1 => "Halloween",
                2 => "Natale",
                3 => "S. Valentino",
                4 => "S. Patrizio",
                5 => "Diwali",
                6 => "Pasqua",
                7 => "Founders",
                _ => "Auto"
            };

            if (_patcher.IsHookV4Installed(managedDir))
            {
                statusMessage = $"Evento: {label} (al prox livello)";
                return true;
            }

            if (_locator.IsGameRunning())
            {
                statusMessage = $"Evento {label} salvato (riavvia 1 volta)";
                return true;
            }

            if (_patcher.InstallOrUpgradeIlHook(managedDir, out string err))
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
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella Coloring Pixels non trovata";
            return false;
        }

        try
        {
            int clamped = Math.Clamp(style, 0, 3);
            _ipc.WriteHighlightStyle(managedDir, clamped);

            string label = clamped switch { 1 => "Ciano", 2 => "Giallo", 3 => "Anteprima", _ => "Grigio" };
            if (_patcher.IsHookV4Installed(managedDir))
            {
                statusMessage = $"Evidenzia: {label}";
                return true;
            }

            if (_locator.IsGameRunning())
            {
                statusMessage = $"Salvato ({label}) — riavvia 1 volta";
                return true;
            }

            if (_patcher.InstallOrUpgradeIlHook(managedDir, out string err))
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
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella Coloring Pixels non trovata";
            return false;
        }

        try
        {
            int clamped = Math.Clamp(radius, 0, 2);
            _ipc.WriteBrushRadius(managedDir, clamped);

            string label = clamped switch { 1 => "3×3", 2 => "5×5", _ => "1×1" };
            if (_patcher.IsHookV4Installed(managedDir))
            {
                statusMessage = $"Pennello {label} attivo live";
                return true;
            }

            if (_locator.IsGameRunning())
            {
                statusMessage = $"Pennello {label} salvato (riavvia 1 volta)";
                return true;
            }

            if (_patcher.InstallOrUpgradeIlHook(managedDir, out string err))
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
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella Coloring Pixels non trovata";
            return false;
        }

        if (!_patcher.IsHookV4Installed(managedDir))
        {
            statusMessage = "Riavvia il gioco 1 volta per attivare Trova";
            return false;
        }

        try
        {
            _ipc.RequestFocusMissingPixel(managedDir);
            statusMessage = "Camera centrata sul pixel";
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
        string? managedDir = _locator.FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "Cartella di Coloring Pixels non trovata";
            return false;
        }

        try
        {
            _ipc.WriteModFlags(managedDir, states);

            if (_patcher.IsHookV3Installed(managedDir))
            {
                statusMessage = "Mod aggiornata live";
                return true;
            }

            if (_patcher.IsHookV1Installed(managedDir))
            {
                if (!_locator.IsGameRunning())
                    _patcher.InstallOrUpgradeIlHook(managedDir, out _);
                statusMessage = "Mod aggiornata live";
                return true;
            }

            if (_locator.IsGameRunning())
            {
                statusMessage = "Salvato: riavvia il gioco 1 volta per attivare";
                return true;
            }

            if (!_patcher.InstallOrUpgradeIlHook(managedDir, out string patchErr))
            {
                statusMessage = "Errore patch DLL: " + patchErr;
                return false;
            }

            statusMessage = "Mod installata: avvia il gioco";
            return true;
        }
        catch (Exception ex)
        {
            statusMessage = "Errore Mod: " + ex.Message;
            return false;
        }
    }
}
