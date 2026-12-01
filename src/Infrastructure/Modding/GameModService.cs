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

        if (_patcher.IsHookV3Installed(managedDir))
            return true;

        if (_locator.IsGameRunning())
        {
            status = "Hook in attesa: si aggiorna alla chiusura del gioco";
            return false;
        }

        if (_patcher.InstallOrUpgradeIlHook(managedDir, out string err))
        {
            status = "Mod Menu pronto";
            return true;
        }

        status = "Errore pre-patch: " + err;
        return false;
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
