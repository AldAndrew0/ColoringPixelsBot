using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

internal interface IGameModService
{
    ModStates GetCurrentModStates();
    bool EnsureHookPreinstalledSilently(out string status);
    bool SetModStates(ModStates states, out string statusMessage);
    bool TryReadLiveGameState(out LiveGameState? state);
    bool RequestAndReadLiveState(out LiveGameState? state, int timeoutMs = 180);
}
