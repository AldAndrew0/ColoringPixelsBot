using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Gestisce lo scambio file IPC con l'hook Unity (flag mod live, richiesta sync e lettura pb_state.txt).
/// </summary>
internal sealed class GameStateIpcBridge
{
    public const string FlagFileNoErrors    = "pb_noerrors.flag";
    public const string FlagFileHighlighter = "pb_highlight.flag";
    public const string FlagFileSyncReq     = "pb_sync_req.flag";
    public const string StateFileName       = "pb_state.txt";
    public const string EngineCmdFileName   = "pb_engine.cmd";
    public const string BrushCfgFileName       = "pb_brush.cfg";
    public const string FocusReqFileName       = "pb_focus.req";
    public const string HighlightStyleFileName = "pb_highlight_style.cfg";
    public const string SeasonalCfgFileName    = "pb_seasonal.cfg";

    public int ReadSeasonalOverride(string? managedDir)
    {
        if (string.IsNullOrEmpty(managedDir))
            return -1;

        string path = Path.Combine(managedDir, SeasonalCfgFileName);
        if (!File.Exists(path))
            return -1;

        try
        {
            if (int.TryParse(File.ReadAllText(path).Trim(), out int s))
                return Math.Clamp(s, -1, 7);
        }
        catch { }
        return -1;
    }

    public void WriteSeasonalOverride(string managedDir, int seasonalCode)
    {
        int clamped = Math.Clamp(seasonalCode, -1, 7);
        string path = Path.Combine(managedDir, SeasonalCfgFileName);
        if (clamped < 0)
        {
            if (File.Exists(path)) File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, clamped.ToString());
        }
    }

    public int ReadHighlightStyle(string? managedDir)
    {
        if (string.IsNullOrEmpty(managedDir))
            return 0;

        string path = Path.Combine(managedDir, HighlightStyleFileName);
        if (!File.Exists(path))
            return 0;

        try
        {
            if (int.TryParse(File.ReadAllText(path).Trim(), out int s))
                return Math.Clamp(s, 0, 5);
        }
        catch { }
        return 0;
    }

    public void WriteHighlightStyle(string managedDir, int style)
    {
        int clamped = Math.Clamp(style, 0, 5);
        string path = Path.Combine(managedDir, HighlightStyleFileName);
        if (clamped <= 0)
        {
            if (File.Exists(path)) File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, clamped.ToString());
        }
    }

    public void RequestFocusMissingPixel(string managedDir)
    {
        File.WriteAllText(Path.Combine(managedDir, FocusReqFileName), "1");
    }

    public int ReadBrushRadius(string? managedDir)
    {
        if (string.IsNullOrEmpty(managedDir))
            return 0;

        string path = Path.Combine(managedDir, BrushCfgFileName);
        if (!File.Exists(path))
            return 0;

        try
        {
            if (int.TryParse(File.ReadAllText(path).Trim(), out int r))
                return Math.Clamp(r, 0, 2);
        }
        catch { }
        return 0;
    }

    public void WriteBrushRadius(string managedDir, int radius)
    {
        int clamped = Math.Clamp(radius, 0, 2);
        string path = Path.Combine(managedDir, BrushCfgFileName);
        if (clamped <= 0)
        {
            if (File.Exists(path)) File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, clamped.ToString());
        }
    }

    public void WriteEngineCommand(string managedDir, int pixelsPerFrame, bool activeColorOnly)
    {
        int clamped = Math.Clamp(pixelsPerFrame, 1, 999999);
        int encoded = activeColorOnly ? (1_000_000 + clamped) : clamped;
        File.WriteAllText(Path.Combine(managedDir, EngineCmdFileName), encoded.ToString());
    }

    public void ClearEngineCommand(string managedDir)
    {
        string path = Path.Combine(managedDir, EngineCmdFileName);
        if (File.Exists(path))
        {
            try { File.Delete(path); } catch { }
        }
    }

    public bool IsEngineCommandActive(string managedDir)
    {
        return File.Exists(Path.Combine(managedDir, EngineCmdFileName));
    }

    public ModStates ReadModFlags(string? managedDir)
    {
        if (string.IsNullOrEmpty(managedDir))
            return new ModStates(false, false);

        return new ModStates(
            NoErrorsEnabled: File.Exists(Path.Combine(managedDir, FlagFileNoErrors)),
            HighlighterEnabled: File.Exists(Path.Combine(managedDir, FlagFileHighlighter)));
    }

    public void WriteModFlags(string managedDir, ModStates states)
    {
        string noErrPath = Path.Combine(managedDir, FlagFileNoErrors);
        string highPath  = Path.Combine(managedDir, FlagFileHighlighter);

        if (states.NoErrorsEnabled)
            File.WriteAllText(noErrPath, "1");
        else if (File.Exists(noErrPath))
            File.Delete(noErrPath);

        if (states.HighlighterEnabled)
            File.WriteAllText(highPath, "1");
        else if (File.Exists(highPath))
            File.Delete(highPath);
    }

    public bool RequestAndReadLiveState(string managedDir, out LiveGameState? state, int timeoutMs = 180)
    {
        string reqPath = Path.Combine(managedDir, FlagFileSyncReq);
        try
        {
            File.WriteAllText(reqPath, "1");
            int waited = 0;
            while (waited < timeoutMs && File.Exists(reqPath))
            {
                Thread.Sleep(8);
                waited += 8;
            }
        }
        catch { }

        return TryReadLiveGameState(managedDir, out state);
    }

    private static string? ReadAllTextShared(string path)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs);
                return sr.ReadToEnd();
            }
            catch (IOException)
            {
                Thread.Sleep(15);
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    public bool TryReadLiveGameState(string managedDir, out LiveGameState? state)
    {
        state = null;
        string path = Path.Combine(managedDir, StateFileName);
        if (!File.Exists(path))
            return false;

        try
        {
            string? raw = ReadAllTextShared(path);
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            int nl = raw.IndexOf('\n');
            string header = nl >= 0 ? raw.Substring(0, nl).Trim() : raw.Trim();
            string body   = nl >= 0 ? raw.Substring(nl + 1).Trim() : string.Empty;

            string[] p = header.Split(',');

            // Formato WooLoop:
            // WLP,totalRoutes,remRoutes,totalPins,selectedRoute,currStep,totalSteps,gameOver
            if (p.Length >= 8 && p[0] == "WLP")
            {
                if (!int.TryParse(p[1], out int totalRoutes) ||
                    !int.TryParse(p[2], out int remRoutes) ||
                    !int.TryParse(p[3], out int totalPins) ||
                    !int.TryParse(p[4], out int selectedRoute) ||
                    !int.TryParse(p[5], out int currStep) ||
                    !int.TryParse(p[6], out int totalSteps) ||
                    !int.TryParse(p[7], out int gameOverInt))
                {
                    return false;
                }

                if (totalRoutes < 1)
                    return false;

                state = new LiveGameState
                {
                    IsWooLoop       = true,
                    TotalColors     = totalRoutes,
                    RemainingColors = Math.Max(0, remRoutes),
                    SelectedColorId = selectedRoute >= 0 ? selectedRoute + 1 : 0,
                    TotalPins       = Math.Max(0, totalPins),
                    CurrentStep     = Math.Max(0, currStep),
                    TotalSteps      = Math.Max(0, totalSteps),
                    IsGameOver      = gameOverInt != 0
                };
                return true;
            }

            // Formato 3D Coloring Voxels:
            // V3D,xBounds,yBounds,zBounds,selectedLayer,totalColors,remColors,selectedCol,layerClickableCount,activeColorCount
            if (p.Length >= 10 && p[0] == "V3D")
            {
                if (!int.TryParse(p[1], out int xb) ||
                    !int.TryParse(p[2], out int yb) ||
                    !int.TryParse(p[3], out int zb) ||
                    !int.TryParse(p[4], out int selLayer) ||
                    !int.TryParse(p[5], out int totCols) ||
                    !int.TryParse(p[6], out int remCols) ||
                    !int.TryParse(p[7], out int selCol) ||
                    !int.TryParse(p[8], out int layerRem) ||
                    !int.TryParse(p[9], out int activeCnt))
                {
                    return false;
                }

                if (xb < 1 || yb < 1 || zb < 1 || totCols < 1)
                    return false;

                state = new LiveGameState
                {
                    Is3DVoxel         = true,
                    Cols              = xb,
                    Rows              = zb,
                    CurrentLayer      = selLayer + 1,
                    TotalLayers       = yb,
                    TotalColors       = totCols,
                    RemainingColors   = remCols,
                    SelectedColorId   = selCol + 1,
                    RemainingVoxels   = layerRem,
                    ActiveColorVoxels = activeCnt
                };
                return true;
            }

            if (p.Length < 11)
                return false;

            if (!int.TryParse(p[0], out int cols) ||
                !int.TryParse(p[1], out int rows) ||
                !int.TryParse(p[2], out int totalColors) ||
                !int.TryParse(p[3], out int remColors) ||
                !int.TryParse(p[4], out int selectedId) ||
                !int.TryParse(p[5], out int scrW) ||
                !int.TryParse(p[6], out int scrH) ||
                !int.TryParse(p[7], out int s0x100) ||
                !int.TryParse(p[8], out int s0y100) ||
                !int.TryParse(p[9], out int s1x100) ||
                !int.TryParse(p[10], out int s1y100))
            {
                return false;
            }

            if (cols < 2 || rows < 2 || totalColors < 1 || scrW < 100 || scrH < 100)
                return false;

            var targets = new List<GridCellCoord>(256);
            if (!string.IsNullOrEmpty(body))
            {
                int pos = 0;
                int len = body.Length;
                while (pos < len)
                {
                    int semi = body.IndexOf(';', pos);
                    if (semi < 0) semi = len;
                    if (semi > pos)
                    {
                        int colon = body.IndexOf(':', pos, semi - pos);
                        if (colon > pos && colon < semi - 1)
                        {
                            if (int.TryParse(body.AsSpan(pos, colon - pos), out int gx) &&
                                int.TryParse(body.AsSpan(colon + 1, semi - colon - 1), out int gy))
                            {
                                targets.Add(new GridCellCoord(gx, gy));
                            }
                        }
                    }
                    pos = semi + 1;
                }
            }

            state = new LiveGameState
            {
                Cols            = cols,
                Rows            = rows,
                TotalColors     = totalColors,
                RemainingColors = remColors,
                SelectedColorId = selectedId,
                UnityScreenW    = scrW,
                UnityScreenH    = scrH,
                Cell0UnityX     = s0x100 / 100.0,
                Cell0UnityY     = s0y100 / 100.0,
                CellEndUnityX   = s1x100 / 100.0,
                CellEndUnityY   = s1y100 / 100.0,
                TargetCells     = targets
            };
            return true;
        }
        catch
        {
            return false;
        }
    }
}
