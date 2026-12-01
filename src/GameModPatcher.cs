using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PixelBot;

internal readonly record struct GridCellCoord(int X, int Y);

/// <summary>
/// Stato live esportato direttamente dalla camera e dalla tilemap di Unity (ClickTest).
/// Contiene le dimensioni esatte della griglia, i colori rimanenti, il colore attualmente selezionato,
/// la dimensione esatta del singolo pixel quadrato sullo schermo e l'elenco preciso di tutte le celle
/// non ancora colorate del colore selezionato (zero onde a vuoto!).
/// </summary>
internal sealed class LiveGameState
{
    public int Cols { get; init; }
    public int Rows { get; init; }
    public int TotalColors { get; init; }
    public int RemainingColors { get; init; }
    public int SelectedColorId { get; init; }
    public int UnityScreenW { get; init; }
    public int UnityScreenH { get; init; }
    public double Cell0UnityX { get; init; }
    public double Cell0UnityY { get; init; }
    public double CellEndUnityX { get; init; }
    public double CellEndUnityY { get; init; }
    public List<GridCellCoord> TargetCells { get; init; } = new();

    public double GetPixelSquareWidth(Rectangle clientRect)
    {
        if (Cols <= 1 || UnityScreenW <= 0) return 0;
        double dxUnity = Math.Abs(CellEndUnityX - Cell0UnityX) / (Cols - 1);
        return dxUnity * ((double)clientRect.Width / UnityScreenW);
    }

    public double GetPixelSquareHeight(Rectangle clientRect)
    {
        if (Rows <= 1 || UnityScreenH <= 0) return 0;
        double dyUnity = Math.Abs(CellEndUnityY - Cell0UnityY) / (Rows - 1);
        return dyUnity * ((double)clientRect.Height / UnityScreenH);
    }

    /// <summary>
    /// Calcola le coordinate schermo Windows ESATTE al sub-pixel del centro della cella quadrata (gridX, gridY),
    /// invertendo esattamente ClickTest::CastRay (indipendente da DPI, zoom, pan o forma del disegno).
    /// </summary>
    public Point GetExactScreenPoint(int gridX, int gridY, Rectangle clientRect, double subOffsetX = 0.0, double subOffsetY = 0.0)
    {
        double stepUx = (Cols > 1) ? (CellEndUnityX - Cell0UnityX) / (Cols - 1) : 0.0;
        double stepUy = (Rows > 1) ? (CellEndUnityY - Cell0UnityY) / (Rows - 1) : 0.0;

        double ux = Cell0UnityX + (gridX + subOffsetX) * stepUx;
        double uy = Cell0UnityY + (gridY + subOffsetY) * stepUy;

        double scaleX = (double)clientRect.Width  / Math.Max(1, UnityScreenW);
        double scaleY = (double)clientRect.Height / Math.Max(1, UnityScreenH);

        int winX = clientRect.Left + (int)Math.Round(ux * scaleX);
        int winY = clientRect.Top  + (int)Math.Round((UnityScreenH - uy) * scaleY);
        return new Point(winX, winY);
    }
}

/// <summary>
/// Patcher IL integrato basato su Mono.Cecil (senza dnSpy e senza mai chiudere forzatamente il gioco).
/// Hook v3 in ClickTest:
/// 1. Auto-Cancellazione Errori (toggle live via pb_noerrors.flag).
/// 2. Evidenziatore Dinamico (toggle live via pb_highlight.flag).
/// 3. Telemetria Live & Targeting Esatto (esporta pb_state.txt con dimensioni griglia, colori,
///    coordinate esatte WorldToScreenPoint della camera Unity e lista esatta celle del colore selezionato).
/// </summary>
internal static class GameModPatcher
{
    private const string FieldNoErrors        = "PB_NoErrors";
    private const string FieldHighlighter     = "PB_Highlighter";
    private const string FieldTick            = "PB_Tick";
    private const string FieldLastStateHash   = "PB_LastStateHash";
    private const string FieldHookV31         = "PB_HookV31";
    private const string MethodSyncFlags      = "PB_SyncFlags";
    private const string MethodExportState    = "PB_ExportFullState";

    private const string FlagFileNoErrors     = "pb_noerrors.flag";
    private const string FlagFileHighlighter  = "pb_highlight.flag";
    private const string FlagFileSyncReq      = "pb_sync_req.flag";
    private const string StateFileName        = "pb_state.txt";

    public static bool IsGameRunning()
    {
        return Process.GetProcessesByName("ColoringPixels").Length > 0;
    }

    public static string? FindManagedDirectory()
    {
        foreach (var proc in Process.GetProcessesByName("ColoringPixels"))
        {
            try
            {
                string? exePath = proc.MainModule?.FileName;
                if (!string.IsNullOrEmpty(exePath))
                {
                    string? gameDir = Path.GetDirectoryName(exePath);
                    if (!string.IsNullOrEmpty(gameDir))
                    {
                        string candidate = Path.Combine(gameDir, "ColoringPixels_Data", "Managed");
                        if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                            return candidate;
                    }
                }
            }
            catch { }
        }

        string[] commonPaths =
        {
            @"C:\Program Files (x86)\Steam\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"C:\Program Files\Steam\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"D:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"E:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"F:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed"
        };

        foreach (string p in commonPaths)
        {
            if (File.Exists(Path.Combine(p, "Assembly-CSharp.dll")))
                return p;
        }

        string vdfPath = @"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf";
        if (File.Exists(vdfPath))
        {
            try
            {
                foreach (string line in File.ReadAllLines(vdfPath))
                {
                    if (line.Contains("\"path\"", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = line.Split('"');
                        if (parts.Length >= 4)
                        {
                            string libPath = parts[3].Replace(@"\\", @"\");
                            string candidate = Path.Combine(libPath, "steamapps", "common", "Coloring Pixels", "ColoringPixels_Data", "Managed");
                            if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                                return candidate;
                        }
                    }
                }
            }
            catch { }
        }

        return null;
    }

    public static bool IsHookV1Installed(string managedDir)
    {
        string dllPath = Path.Combine(managedDir, "Assembly-CSharp.dll");
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? clickTest = asm.MainModule.GetType("ClickTest");
            if (clickTest == null)
                return false;

            return clickTest.Fields.Any(f => f.Name == FieldNoErrors) &&
                   clickTest.Fields.Any(f => f.Name == FieldHighlighter) &&
                   clickTest.Methods.Any(m => m.Name == MethodSyncFlags);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsHookV3Installed(string managedDir)
    {
        string dllPath = Path.Combine(managedDir, "Assembly-CSharp.dll");
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? clickTest = asm.MainModule.GetType("ClickTest");
            if (clickTest == null)
                return false;

            return clickTest.Fields.Any(f => f.Name == FieldNoErrors) &&
                   clickTest.Fields.Any(f => f.Name == FieldHighlighter) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV31) &&
                   clickTest.Methods.Any(m => m.Name == MethodSyncFlags) &&
                   clickTest.Methods.Any(m => m.Name == MethodExportState);
        }
        catch
        {
            return false;
        }
    }

    public static void GetCurrentModStates(string? managedDir, out bool noErrorsEnabled, out bool highlighterEnabled)
    {
        noErrorsEnabled = false;
        highlighterEnabled = false;
        if (string.IsNullOrEmpty(managedDir))
            return;

        noErrorsEnabled    = File.Exists(Path.Combine(managedDir, FlagFileNoErrors));
        highlighterEnabled = File.Exists(Path.Combine(managedDir, FlagFileHighlighter));
    }

    /// <summary>
    /// Richiede a Unity un export istantaneo di pb_state.txt (attende al max timeoutMs che Unity processi la richiesta).
    /// </summary>
    public static bool RequestAndReadLiveState(out LiveGameState? state, int timeoutMs = 180)
    {
        state = null;
        string? managedDir = FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
            return false;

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

        return TryReadLiveGameState(out state);
    }

    public static bool TryReadLiveGameState(out LiveGameState? state)
    {
        state = null;
        string? managedDir = FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
            return false;

        string path = Path.Combine(managedDir, StateFileName);
        if (!File.Exists(path))
            return false;

        try
        {
            string raw = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            int nl = raw.IndexOf('\n');
            string header = nl >= 0 ? raw.Substring(0, nl).Trim() : raw.Trim();
            string body   = nl >= 0 ? raw.Substring(nl + 1).Trim() : string.Empty;

            string[] p = header.Split(',');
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

    public static bool EnsureHookPreinstalledSilently(out string status)
    {
        status = string.Empty;
        string? managedDir = FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
            return false;

        if (IsHookV3Installed(managedDir))
            return true;

        if (IsGameRunning())
        {
            status = "⏳ Hook v3 in attesa: si aggiorna appena chiudi il gioco";
            return false;
        }

        if (InstallOrUpgradeIlHook(managedDir, out string err))
        {
            status = "✅ Mod Menu & Sniper Pixel-Perfect pronti!";
            return true;
        }

        status = "⚠️ Errore pre-patch: " + err;
        return false;
    }

    public static bool SetModStates(bool enableNoErrors, bool enableHighlighter, out string statusMessage)
    {
        statusMessage = string.Empty;

        string? managedDir = FindManagedDirectory();
        if (string.IsNullOrEmpty(managedDir))
        {
            statusMessage = "❌ Cartella di Coloring Pixels non trovata!";
            return false;
        }

        try
        {
            string noErrPath = Path.Combine(managedDir, FlagFileNoErrors);
            string highPath  = Path.Combine(managedDir, FlagFileHighlighter);

            if (enableNoErrors)
                File.WriteAllText(noErrPath, "1");
            else if (File.Exists(noErrPath))
                File.Delete(noErrPath);

            if (enableHighlighter)
                File.WriteAllText(highPath, "1");
            else if (File.Exists(highPath))
                File.Delete(highPath);

            if (IsHookV3Installed(managedDir))
            {
                statusMessage = "✅ Mod aggiornata live nel gioco!";
                return true;
            }

            if (IsHookV1Installed(managedDir))
            {
                if (!IsGameRunning())
                    InstallOrUpgradeIlHook(managedDir, out _);
                statusMessage = "✅ Mod aggiornata live nel gioco!";
                return true;
            }

            if (IsGameRunning())
            {
                statusMessage = "⏳ Salvato! Chiudi e riapri il gioco 1 volta per attivare";
                return true;
            }

            if (!InstallOrUpgradeIlHook(managedDir, out string patchErr))
            {
                statusMessage = "❌ Errore patch DLL: " + patchErr;
                return false;
            }

            statusMessage = "✅ Mod installata! Avvia il gioco (poi sempre live)";
            return true;
        }
        catch (Exception ex)
        {
            statusMessage = "❌ Errore Mod: " + ex.Message;
            return false;
        }
    }

    internal static bool InstallOrUpgradeIlHook(string managedDir, out string errorMsg, bool checkGameRunning = true)
    {
        errorMsg = string.Empty;

        if (checkGameRunning && IsGameRunning())
        {
            errorMsg = "Il gioco è attualmente aperto.";
            return false;
        }

        string dllPath      = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string cleanBackup  = Path.Combine(managedDir, "Assembly-CSharp_PixelBot_Clean.dll");
        string legacyBackup = Path.Combine(managedDir, "Assembly-CSharp_BACKUP.dll");
        string tempPath     = Path.Combine(managedDir, "Assembly-CSharp_PATCHED.dll");

        if (IsHookV3Installed(managedDir))
            return true;

        bool hasV1 = IsHookV1Installed(managedDir);
        if (!hasV1)
        {
            if (!File.Exists(cleanBackup))
                File.Copy(dllPath, cleanBackup, overwrite: false);
            if (!File.Exists(legacyBackup))
                File.Copy(dllPath, legacyBackup, overwrite: false);
        }

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDir);

        var readerParams = new ReaderParameters
        {
            AssemblyResolver = resolver,
            ReadWrite = false,
            InMemory = true
        };

        using (var asm = AssemblyDefinition.ReadAssembly(dllPath, readerParams))
        using (var mscor = AssemblyDefinition.ReadAssembly(Path.Combine(managedDir, "mscorlib.dll"), readerParams))
        using (var unityCore = AssemblyDefinition.ReadAssembly(Path.Combine(managedDir, "UnityEngine.CoreModule.dll"), readerParams))
        using (var unityGrid = AssemblyDefinition.ReadAssembly(Path.Combine(managedDir, "UnityEngine.GridModule.dll"), readerParams))
        {
            ModuleDefinition mod = asm.MainModule;
            TypeDefinition? clickTest = mod.GetType("ClickTest");
            if (clickTest == null)
            {
                errorMsg = "Classe ClickTest non trovata in Assembly-CSharp.dll.";
                return false;
            }

            // Importa da mscorlib del gioco
            TypeDefinition fileType = mscor.MainModule.GetType("System.IO.File");
            MethodReference fileExistsRef   = mod.ImportReference(fileType.Methods.First(m => m.Name == "Exists" && m.Parameters.Count == 1));
            MethodReference fileDeleteRef   = mod.ImportReference(fileType.Methods.First(m => m.Name == "Delete" && m.Parameters.Count == 1));
            MethodReference fileWriteAllRef = mod.ImportReference(fileType.Methods.First(m => m.Name == "WriteAllText" && m.Parameters.Count == 2));

            TypeDefinition sbType = mscor.MainModule.GetType("System.Text.StringBuilder");
            TypeReference typeSb        = mod.ImportReference(sbType);
            MethodReference sbCtorInt   = mod.ImportReference(sbType.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Int32"));
            MethodReference sbAppendInt = mod.ImportReference(sbType.Methods.First(m => m.Name == "Append" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Int32"));
            MethodReference sbAppendChr = mod.ImportReference(sbType.Methods.First(m => m.Name == "Append" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Char"));
            MethodReference sbToString  = mod.ImportReference(sbType.Methods.First(m => m.Name == "ToString" && m.Parameters.Count == 0));

            // Importa da UnityEngine.CoreModule & GridModule del gioco
            TypeDefinition camType = unityCore.MainModule.GetType("UnityEngine.Camera");
            TypeReference typeCam = mod.ImportReference(camType);
            MethodReference camGetMain = mod.ImportReference(camType.Methods.First(m => m.Name == "get_main" && m.Parameters.Count == 0));
            MethodReference camWorldToScreen = mod.ImportReference(camType.Methods.First(m => m.Name == "WorldToScreenPoint" && m.Parameters.Count == 1));

            TypeDefinition objType = unityCore.MainModule.GetType("UnityEngine.Object");
            MethodReference objOpImplicit = mod.ImportReference(objType.Methods.First(m => m.Name == "op_Implicit" && m.Parameters.Count == 1));

            TypeDefinition scrType = unityCore.MainModule.GetType("UnityEngine.Screen");
            MethodReference scrGetW = mod.ImportReference(scrType.Methods.First(m => m.Name == "get_width"));
            MethodReference scrGetH = mod.ImportReference(scrType.Methods.First(m => m.Name == "get_height"));

            TypeDefinition vec3Type = unityCore.MainModule.GetType("UnityEngine.Vector3");
            TypeReference typeVec3 = mod.ImportReference(vec3Type);
            MethodReference vec3Ctor3 = mod.ImportReference(vec3Type.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 3));
            FieldReference vec3X = mod.ImportReference(vec3Type.Fields.First(f => f.Name == "x"));
            FieldReference vec3Y = mod.ImportReference(vec3Type.Fields.First(f => f.Name == "y"));

            TypeDefinition vec3IntType = unityCore.MainModule.GetType("UnityEngine.Vector3Int");
            TypeReference typeVec3Int = mod.ImportReference(vec3IntType);
            MethodReference vec3IntCtor3 = mod.ImportReference(vec3IntType.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 3));

            TypeDefinition compType = unityCore.MainModule.GetType("UnityEngine.Component");
            MethodReference compGetTransform = mod.ImportReference(compType.Methods.First(m => m.Name == "get_transform"));

            TypeDefinition transType = unityCore.MainModule.GetType("UnityEngine.Transform");
            MethodReference transGetPos   = mod.ImportReference(transType.Methods.First(m => m.Name == "get_position"));
            MethodReference transGetScale = mod.ImportReference(transType.Methods.First(m => m.Name == "get_localScale"));
            MethodReference transGetPar   = mod.ImportReference(transType.Methods.First(m => m.Name == "get_parent"));

            TypeDefinition glType = unityGrid.MainModule.GetType("UnityEngine.GridLayout");
            MethodReference glCellToWorld = mod.ImportReference(glType.Methods.First(m => m.Name == "CellToWorld" && m.Parameters.Count == 1));

            // Campi e metodi originali di ClickTest
            FieldDefinition fCrossLevel       = clickTest.Fields.First(f => f.Name == "crossLevel");
            FieldDefinition fMainGridValues   = clickTest.Fields.First(f => f.Name == "mainGridValues");
            FieldDefinition fSavedGridValues  = clickTest.Fields.First(f => f.Name == "savedGridValues");
            FieldDefinition fSelectedColourID = clickTest.Fields.First(f => f.Name == "selectedColourID");
            FieldDefinition fColourCounts     = clickTest.Fields.First(f => f.Name == "colourCounts");
            FieldDefinition fPixelsColored    = clickTest.Fields.First(f => f.Name == "pixelsColored");
            FieldDefinition fGridLayout       = clickTest.Fields.First(f => f.Name == "gridLayout");
            FieldDefinition fXMax             = clickTest.Fields.First(f => f.Name == "xMax");
            FieldDefinition fYMax             = clickTest.Fields.First(f => f.Name == "yMax");
            FieldDefinition fTilemap          = clickTest.Fields.First(f => f.Name == "tilemap");

            MethodDefinition mSetSingleCell   = clickTest.Methods.First(m => m.Name == "SetSingleCell");
            MethodDefinition mUpdateGrayscale = clickTest.Methods.First(m => m.Name == "UpdateGrayscale");
            MethodDefinition mUpdate          = clickTest.Methods.First(m => m.Name == "Update");
            MethodDefinition mSetup           = clickTest.Methods.First(m => m.Name == "Setup");
            MethodDefinition mCastRay         = clickTest.Methods.First(m => m.Name == "CastRay");
            MethodDefinition mClamp           = clickTest.Methods.First(m => m.Name == "Clamp");

            MethodReference refInt2DGet = (MethodReference)mSetSingleCell.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "Get").Operand;
            MethodReference refInt2DSet = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "Set").Operand;
            MethodReference refGetCompGridLayout = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "GetComponentInParent").Operand;

            FieldDefinition fldNoErr;
            FieldDefinition fldHigh;
            FieldDefinition fldTick;
            MethodDefinition mSync;

            // ── A. INSTALLA HOOK BASE V1 (se non già presente) ──────────────────
            if (!hasV1)
            {
                MethodReference refColorCtor3 = (MethodReference)mSetSingleCell.Body.Instructions
                    .First(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference mr && mr.DeclaringType.Name == "Color").Operand;
                MethodReference refColorWhite = (MethodReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "get_white").Operand;
                MethodReference refSetTileFlags = (MethodReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "SetTileFlags").Operand;
                MethodReference refSetColor = (MethodReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "SetColor").Operand;

                FieldReference refGrayscale = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "grayscale").Operand;
                FieldReference refColours = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "colours").Operand;
                FieldReference refHighContrast = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "highContrast").Operand;
                FieldReference refColorR = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "r").Operand;
                FieldReference refColorG = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "g").Operand;
                FieldReference refColorB = (FieldReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is FieldReference fr && fr.Name == "b").Operand;

                MethodReference refListGetItem = (MethodReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "get_Item").Operand;
                MethodReference refCheckGrayScale = (MethodReference)mUpdateGrayscale.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "CheckGrayScale").Operand;

                TypeReference typeColor = mUpdateGrayscale.Body.Variables[2].VariableType;

                fldNoErr = new FieldDefinition(FieldNoErrors, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                fldHigh  = new FieldDefinition(FieldHighlighter, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                fldTick  = new FieldDefinition(FieldTick, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldNoErr);
                clickTest.Fields.Add(fldHigh);
                clickTest.Fields.Add(fldTick);

                string noErrFlagFull = Path.Combine(managedDir, FlagFileNoErrors);
                string highFlagFull  = Path.Combine(managedDir, FlagFileHighlighter);

                mSync = new MethodDefinition(MethodSyncFlags, MethodAttributes.Public, mod.TypeSystem.Void);
                mSync.Parameters.Add(new ParameterDefinition("forceOnly", ParameterAttributes.None, mod.TypeSystem.Boolean));
                mSync.Body.InitLocals = true;
                mSync.Body.Variables.Add(new VariableDefinition(mod.TypeSystem.Boolean));

                ILProcessor ilSync = mSync.Body.GetILProcessor();
                Instruction lblSetOnly = ilSync.Create(OpCodes.Ldloc_0);
                Instruction lblSyncRet = ilSync.Create(OpCodes.Ret);

                ilSync.Emit(OpCodes.Ldstr, noErrFlagFull);
                ilSync.Emit(OpCodes.Call, fileExistsRef);
                ilSync.Emit(OpCodes.Stsfld, fldNoErr);

                ilSync.Emit(OpCodes.Ldstr, highFlagFull);
                ilSync.Emit(OpCodes.Call, fileExistsRef);
                ilSync.Emit(OpCodes.Stloc_0);

                ilSync.Emit(OpCodes.Ldarg_1);
                ilSync.Emit(OpCodes.Brtrue, lblSetOnly);

                ilSync.Emit(OpCodes.Ldloc_0);
                ilSync.Emit(OpCodes.Ldsfld, fldHigh);
                ilSync.Emit(OpCodes.Beq, lblSyncRet);

                ilSync.Emit(OpCodes.Ldloc_0);
                ilSync.Emit(OpCodes.Stsfld, fldHigh);
                ilSync.Emit(OpCodes.Ldarg_0);
                ilSync.Emit(OpCodes.Call, mUpdateGrayscale);
                ilSync.Emit(OpCodes.Ret);

                ilSync.Append(lblSetOnly);
                ilSync.Emit(OpCodes.Stsfld, fldHigh);
                ilSync.Append(lblSyncRet);

                clickTest.Methods.Add(mSync);

                // Riscrivi UpdateGrayscale()
                mUpdateGrayscale.Body.Instructions.Clear();
                mUpdateGrayscale.Body.Variables.Clear();
                mUpdateGrayscale.Body.InitLocals = true;

                var vUgI    = new VariableDefinition(mod.TypeSystem.Int32);
                var vUgJ    = new VariableDefinition(mod.TypeSystem.Int32);
                var vUgCol  = new VariableDefinition(typeColor);
                var vUgPos  = new VariableDefinition(typeVec3Int);
                var vUgCol2 = new VariableDefinition(typeColor);
                var vUgPos2 = new VariableDefinition(typeVec3Int);
                mUpdateGrayscale.Body.Variables.Add(vUgI);
                mUpdateGrayscale.Body.Variables.Add(vUgJ);
                mUpdateGrayscale.Body.Variables.Add(vUgCol);
                mUpdateGrayscale.Body.Variables.Add(vUgPos);
                mUpdateGrayscale.Body.Variables.Add(vUgCol2);
                mUpdateGrayscale.Body.Variables.Add(vUgPos2);

                ILProcessor ilUg = mUpdateGrayscale.Body.GetILProcessor();

                Instruction ugOuterCheck = ilUg.Create(OpCodes.Ldloc_0);
                Instruction ugInnerStart = ilUg.Create(OpCodes.Ldc_I4_0);
                Instruction ugInnerCheck = ilUg.Create(OpCodes.Ldloc_1);
                Instruction ugBodyStart  = ilUg.Create(OpCodes.Ldarg_0);
                Instruction ugWhiteCell  = ilUg.Create(OpCodes.Call, refColorWhite);
                Instruction ugSetUncol   = ilUg.Create(OpCodes.Ldloca_S, vUgPos);
                Instruction ugCheckColrd = ilUg.Create(OpCodes.Ldarg_0);
                Instruction ugClampStart = ilUg.Create(OpCodes.Ldloca_S, vUgCol2);
                Instruction ugApplyColrd = ilUg.Create(OpCodes.Ldloca_S, vUgPos2);
                Instruction ugIncJ       = ilUg.Create(OpCodes.Ldloc_1);
                Instruction ugRet        = ilUg.Create(OpCodes.Ret);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldc_I4_1);
                ilUg.Emit(OpCodes.Call, mSync);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Brfalse, ugRet);

                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Stloc_0);
                ilUg.Emit(OpCodes.Br, ugOuterCheck);

                ilUg.Append(ugInnerStart);
                ilUg.Emit(OpCodes.Stloc_1);
                ilUg.Emit(OpCodes.Br, ugInnerCheck);

                ilUg.Append(ugBodyStart);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Ldc_I4_M1);
                ilUg.Emit(OpCodes.Bne_Un, ugCheckColrd);

                ilUg.Emit(OpCodes.Ldsfld, fldHigh);
                ilUg.Emit(OpCodes.Brfalse, ugWhiteCell);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSelectedColourID);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fMainGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Bne_Un, ugWhiteCell);

                ilUg.Emit(OpCodes.Ldc_R4, 0.5f);
                ilUg.Emit(OpCodes.Ldc_R4, 0.5f);
                ilUg.Emit(OpCodes.Ldc_R4, 0.5f);
                ilUg.Emit(OpCodes.Newobj, refColorCtor3);
                ilUg.Emit(OpCodes.Stloc_2);
                ilUg.Emit(OpCodes.Br, ugSetUncol);

                ilUg.Append(ugWhiteCell);
                ilUg.Emit(OpCodes.Stloc_2);

                ilUg.Append(ugSetUncol);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Call, vec3IntCtor3);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fTilemap);
                ilUg.Emit(OpCodes.Ldloc_3);
                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Callvirt, refSetTileFlags);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fTilemap);
                ilUg.Emit(OpCodes.Ldloc_3);
                ilUg.Emit(OpCodes.Ldloc_2);
                ilUg.Emit(OpCodes.Callvirt, refSetColor);

                ilUg.Append(ugCheckColrd);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Ble, ugIncJ);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fCrossLevel);
                ilUg.Emit(OpCodes.Ldfld, refGrayscale);
                ilUg.Emit(OpCodes.Brfalse, ugIncJ);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fCrossLevel);
                ilUg.Emit(OpCodes.Ldfld, refColours);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Ldc_I4_1);
                ilUg.Emit(OpCodes.Sub);
                ilUg.Emit(OpCodes.Callvirt, refListGetItem);
                ilUg.Emit(OpCodes.Stloc_S, vUgCol2);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSelectedColourID);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Beq, ugClampStart);

                ilUg.Emit(OpCodes.Ldloc_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fCrossLevel);
                ilUg.Emit(OpCodes.Call, refCheckGrayScale);
                ilUg.Emit(OpCodes.Stloc_S, vUgCol2);

                ilUg.Append(ugClampStart);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldloc_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldfld, refColorR);
                ilUg.Emit(OpCodes.Ldc_R4, 0.2f);
                ilUg.Emit(OpCodes.Ldc_R4, 1f);
                ilUg.Emit(OpCodes.Call, mClamp);
                ilUg.Emit(OpCodes.Stfld, refColorR);

                ilUg.Emit(OpCodes.Ldloca_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldloc_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldfld, refColorG);
                ilUg.Emit(OpCodes.Ldc_R4, 0.2f);
                ilUg.Emit(OpCodes.Ldc_R4, 1f);
                ilUg.Emit(OpCodes.Call, mClamp);
                ilUg.Emit(OpCodes.Stfld, refColorG);

                ilUg.Emit(OpCodes.Ldloca_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldloc_S, vUgCol2);
                ilUg.Emit(OpCodes.Ldfld, refColorB);
                ilUg.Emit(OpCodes.Ldc_R4, 0.2f);
                ilUg.Emit(OpCodes.Ldc_R4, 1f);
                ilUg.Emit(OpCodes.Call, mClamp);
                ilUg.Emit(OpCodes.Stfld, refColorB);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fCrossLevel);
                ilUg.Emit(OpCodes.Ldfld, refHighContrast);
                ilUg.Emit(OpCodes.Ldc_I4_2);
                ilUg.Emit(OpCodes.Blt, ugApplyColrd);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fSavedGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fMainGridValues);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Call, refInt2DGet);
                ilUg.Emit(OpCodes.Beq, ugApplyColrd);

                ilUg.Emit(OpCodes.Call, refColorWhite);
                ilUg.Emit(OpCodes.Stloc_S, vUgCol2);

                ilUg.Append(ugApplyColrd);
                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldloc_1);
                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Call, vec3IntCtor3);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fTilemap);
                ilUg.Emit(OpCodes.Ldloc_S, vUgPos2);
                ilUg.Emit(OpCodes.Ldc_I4_0);
                ilUg.Emit(OpCodes.Callvirt, refSetTileFlags);

                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fTilemap);
                ilUg.Emit(OpCodes.Ldloc_S, vUgPos2);
                ilUg.Emit(OpCodes.Ldloc_S, vUgCol2);
                ilUg.Emit(OpCodes.Callvirt, refSetColor);

                ilUg.Append(ugIncJ);
                ilUg.Emit(OpCodes.Ldc_I4_1);
                ilUg.Emit(OpCodes.Add);
                ilUg.Emit(OpCodes.Stloc_1);

                ilUg.Append(ugInnerCheck);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fYMax);
                ilUg.Emit(OpCodes.Blt, ugBodyStart);

                ilUg.Emit(OpCodes.Ldloc_0);
                ilUg.Emit(OpCodes.Ldc_I4_1);
                ilUg.Emit(OpCodes.Add);
                ilUg.Emit(OpCodes.Stloc_0);

                ilUg.Append(ugOuterCheck);
                ilUg.Emit(OpCodes.Ldarg_0);
                ilUg.Emit(OpCodes.Ldfld, fXMax);
                ilUg.Emit(OpCodes.Blt, ugInnerStart);

                ilUg.Append(ugRet);

                // Patch SetSingleCell(int x, int y)
                ConvertShortBranchesToFull(mSetSingleCell.Body);
                ILProcessor ilSc = mSetSingleCell.Body.GetILProcessor();

                Instruction firstSavedCheck = mSetSingleCell.Body.Instructions
                    .First(i => i.OpCode == OpCodes.Ldarg_0 &&
                                i.Next != null &&
                                i.Next.OpCode == OpCodes.Ldfld &&
                                ((FieldReference)i.Next.Operand).Name == "savedGridValues");

                Instruction[] noErrBlock =
                {
                    ilSc.Create(OpCodes.Ldsfld, fldNoErr),
                    ilSc.Create(OpCodes.Brfalse, firstSavedCheck),

                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fSavedGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Call, refInt2DGet),
                    ilSc.Create(OpCodes.Ldc_I4_M1),
                    ilSc.Create(OpCodes.Beq, firstSavedCheck),

                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fSavedGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Call, refInt2DGet),
                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fMainGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Call, refInt2DGet),
                    ilSc.Create(OpCodes.Beq, firstSavedCheck),

                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fSavedGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Ldc_I4_M1),
                    ilSc.Create(OpCodes.Call, refInt2DSet)
                };

                foreach (Instruction ins in noErrBlock)
                    ilSc.InsertBefore(firstSavedCheck, ins);

                Instruction ldc1First = mSetSingleCell.Body.Instructions
                    .First(i => i.OpCode == OpCodes.Ldc_R4 &&
                                i.Next != null && i.Next.OpCode == OpCodes.Ldc_R4 &&
                                i.Next.Next != null && i.Next.Next.OpCode == OpCodes.Ldc_R4 &&
                                i.Next.Next.Next != null && i.Next.Next.Next.OpCode == OpCodes.Newobj);
                Instruction newObjCol  = ldc1First.Next.Next.Next;
                Instruction callSetCol = newObjCol.Next;
                Instruction lblUseGrey = ilSc.Create(OpCodes.Ldc_R4, 0.5f);

                Instruction[] highCheckBlock =
                {
                    ilSc.Create(OpCodes.Ldsfld, fldHigh),
                    ilSc.Create(OpCodes.Brfalse, ldc1First),

                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fSavedGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Call, refInt2DGet),
                    ilSc.Create(OpCodes.Ldc_I4_M1),
                    ilSc.Create(OpCodes.Bne_Un, ldc1First),

                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fSelectedColourID),
                    ilSc.Create(OpCodes.Ldarg_0),
                    ilSc.Create(OpCodes.Ldfld, fMainGridValues),
                    ilSc.Create(OpCodes.Ldarg_1),
                    ilSc.Create(OpCodes.Ldarg_2),
                    ilSc.Create(OpCodes.Call, refInt2DGet),
                    ilSc.Create(OpCodes.Beq, lblUseGrey)
                };

                foreach (Instruction ins in highCheckBlock)
                    ilSc.InsertBefore(ldc1First, ins);

                ilSc.InsertBefore(callSetCol, ilSc.Create(OpCodes.Br, callSetCol));
                ilSc.InsertBefore(callSetCol, lblUseGrey);
                ilSc.InsertBefore(callSetCol, ilSc.Create(OpCodes.Ldc_R4, 0.5f));
                ilSc.InsertBefore(callSetCol, ilSc.Create(OpCodes.Ldc_R4, 0.5f));
                ilSc.InsertBefore(callSetCol, ilSc.Create(OpCodes.Newobj, refColorCtor3));

                ConvertShortBranchesToFull(mUpdate.Body);
                ILProcessor ilUp = mUpdate.Body.GetILProcessor();
                Instruction upFirst = mUpdate.Body.Instructions[0];

                Instruction[] upHook =
                {
                    ilUp.Create(OpCodes.Ldsfld, fldTick),
                    ilUp.Create(OpCodes.Ldc_I4_1),
                    ilUp.Create(OpCodes.Add),
                    ilUp.Create(OpCodes.Dup),
                    ilUp.Create(OpCodes.Stsfld, fldTick),
                    ilUp.Create(OpCodes.Ldc_I4, 15),
                    ilUp.Create(OpCodes.Rem),
                    ilUp.Create(OpCodes.Brtrue, upFirst),
                    ilUp.Create(OpCodes.Ldarg_0),
                    ilUp.Create(OpCodes.Ldc_I4_0),
                    ilUp.Create(OpCodes.Call, mSync)
                };

                foreach (Instruction ins in upHook)
                    ilUp.InsertBefore(upFirst, ins);
            }
            else
            {
                fldTick = clickTest.Fields.First(f => f.Name == FieldTick);
                mSync   = clickTest.Methods.First(m => m.Name == MethodSyncFlags);
            }

            // ── B. INSTALLA / RIPARA HOOK V3.1: PB_ExportFullState(bool force) ──
            // Se esiste già una versione precedente di PB_ExportFullState (es. v3.0), ne riscriviamo
            // il corpo in-place senza duplicare campi, metodi o hook nei chiamanti!
            bool alreadyHadStateMethod = clickTest.Methods.Any(m => m.Name == MethodExportState);
            FieldDefinition fldLastStateHash = clickTest.Fields.FirstOrDefault(f => f.Name == FieldLastStateHash)
                ?? new FieldDefinition(FieldLastStateHash, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
            if (!clickTest.Fields.Contains(fldLastStateHash))
                clickTest.Fields.Add(fldLastStateHash);

            if (!clickTest.Fields.Any(f => f.Name == FieldHookV31))
                clickTest.Fields.Add(new FieldDefinition(FieldHookV31, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean));

            string stateFileFull = Path.Combine(managedDir, StateFileName);
            string syncReqFull   = Path.Combine(managedDir, FlagFileSyncReq);

            MethodDefinition mState;
            if (alreadyHadStateMethod)
            {
                mState = clickTest.Methods.First(m => m.Name == MethodExportState);
                mState.Body.Instructions.Clear();
                mState.Body.Variables.Clear();
                mState.Body.ExceptionHandlers.Clear();
            }
            else
            {
                mState = new MethodDefinition(MethodExportState, MethodAttributes.Public, mod.TypeSystem.Void);
                mState.Parameters.Add(new ParameterDefinition("force", ParameterAttributes.None, mod.TypeSystem.Boolean));
                clickTest.Methods.Add(mState);
            }
            mState.Body.InitLocals = true;

            var vCam    = new VariableDefinition(typeCam);              // 0
            var vTotal  = new VariableDefinition(mod.TypeSystem.Int32); // 1
            var vRem    = new VariableDefinition(mod.TypeSystem.Int32); // 2
            var vK      = new VariableDefinition(mod.TypeSystem.Int32); // 3
            var vPos    = new VariableDefinition(typeVec3);             // 4
            var vScl    = new VariableDefinition(typeVec3);             // 5
            var vC00    = new VariableDefinition(typeVec3);             // 6
            var vC11    = new VariableDefinition(typeVec3);             // 7
            var vCEnd   = new VariableDefinition(typeVec3);             // 8
            var vHalfX  = new VariableDefinition(mod.TypeSystem.Single);// 9
            var vHalfY  = new VariableDefinition(mod.TypeSystem.Single);// 10
            var vS0     = new VariableDefinition(typeVec3);             // 11
            var vS1     = new VariableDefinition(typeVec3);             // 12
            var vS0x    = new VariableDefinition(mod.TypeSystem.Int32); // 13
            var vS0y    = new VariableDefinition(mod.TypeSystem.Int32); // 14
            var vS1x    = new VariableDefinition(mod.TypeSystem.Int32); // 15
            var vS1y    = new VariableDefinition(mod.TypeSystem.Int32); // 16
            var vHash   = new VariableDefinition(mod.TypeSystem.Int32); // 17
            var vSb     = new VariableDefinition(typeSb);               // 18
            var vJ      = new VariableDefinition(mod.TypeSystem.Int32); // 19
            var vI      = new VariableDefinition(mod.TypeSystem.Int32); // 20
            var vTmpV3I = new VariableDefinition(typeVec3Int);          // 21

            foreach (var v in new[] { vCam, vTotal, vRem, vK, vPos, vScl, vC00, vC11, vCEnd, vHalfX, vHalfY, vS0, vS1, vS0x, vS0y, vS1x, vS1y, vHash, vSb, vJ, vI, vTmpV3I })
                mState.Body.Variables.Add(v);

            ILProcessor il = mState.Body.GetILProcessor();
            Instruction lblRet        = il.Create(OpCodes.Ret);
            Instruction lblHasGL      = il.Create(OpCodes.Ldarg_0);
            Instruction lblRemCheck   = il.Create(OpCodes.Ldloc_3);
            Instruction lblRemBody    = il.Create(OpCodes.Ldarg_0);
            Instruction lblRemInc     = il.Create(OpCodes.Ldloc_3);
            Instruction lblDoWrite    = il.Create(OpCodes.Ldloc_S, vHash);
            Instruction lblWriteFile  = il.Create(OpCodes.Ldstr, stateFileFull);
            Instruction lblJCheck     = il.Create(OpCodes.Ldloc_S, vJ);
            Instruction lblJBody      = il.Create(OpCodes.Ldc_I4_0);
            Instruction lblICheck     = il.Create(OpCodes.Ldloc_S, vI);
            Instruction lblIBody      = il.Create(OpCodes.Ldarg_0);
            Instruction lblIInc       = il.Create(OpCodes.Ldloc_S, vI);

            // if (colourCounts == null || xMax <= 1 || yMax <= 1) return;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fColourCounts);
            il.Emit(OpCodes.Brfalse, lblRet);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fXMax);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Ble, lblRet);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fYMax);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Ble, lblRet);

            // Camera mainCam = Camera.main; if (!mainCam) return;
            il.Emit(OpCodes.Call, camGetMain);
            il.Emit(OpCodes.Stloc_0);
            il.Emit(OpCodes.Ldloc_0);
            il.Emit(OpCodes.Call, objOpImplicit);
            il.Emit(OpCodes.Brfalse, lblRet);

            // if (!this.gridLayout) { this.gridLayout = this.transform.parent.GetComponentInParent<GridLayout>(); if (!this.gridLayout) return; }
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fGridLayout);
            il.Emit(OpCodes.Call, objOpImplicit);
            il.Emit(OpCodes.Brtrue, lblHasGL);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, compGetTransform);
            il.Emit(OpCodes.Callvirt, transGetPar);
            il.Emit(OpCodes.Callvirt, refGetCompGridLayout);
            il.Emit(OpCodes.Stfld, fGridLayout);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fGridLayout);
            il.Emit(OpCodes.Call, objOpImplicit);
            il.Emit(OpCodes.Brfalse, lblRet);

            // total = colourCounts.Length; rem = 0; k = 0;
            il.Append(lblHasGL);
            il.Emit(OpCodes.Ldfld, fColourCounts);
            il.Emit(OpCodes.Ldlen);
            il.Emit(OpCodes.Conv_I4);
            il.Emit(OpCodes.Stloc_1);

            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc_2);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc_3);
            il.Emit(OpCodes.Br, lblRemCheck);

            il.Append(lblRemBody);
            il.Emit(OpCodes.Ldfld, fColourCounts);
            il.Emit(OpCodes.Ldloc_3);
            il.Emit(OpCodes.Ldelem_I4);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ble, lblRemInc);

            il.Emit(OpCodes.Ldloc_2);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc_2);

            il.Append(lblRemInc);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc_3);

            il.Append(lblRemCheck);
            il.Emit(OpCodes.Ldloc_1);
            il.Emit(OpCodes.Blt, lblRemBody);

            // pos = transform.position; scl = transform.localScale;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, compGetTransform);
            il.Emit(OpCodes.Callvirt, transGetPos);
            il.Emit(OpCodes.Stloc_S, vPos);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, compGetTransform);
            il.Emit(OpCodes.Callvirt, transGetScale);
            il.Emit(OpCodes.Stloc_S, vScl);

            // c00 = gridLayout.CellToWorld(new Vector3Int(0, 0, 0));
            il.Emit(OpCodes.Ldloca_S, vTmpV3I);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Call, vec3IntCtor3);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fGridLayout);
            il.Emit(OpCodes.Ldloc_S, vTmpV3I);
            il.Emit(OpCodes.Callvirt, glCellToWorld);
            il.Emit(OpCodes.Stloc_S, vC00);

            // c11 = gridLayout.CellToWorld(new Vector3Int(1, 1, 0));
            il.Emit(OpCodes.Ldloca_S, vTmpV3I);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Call, vec3IntCtor3);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fGridLayout);
            il.Emit(OpCodes.Ldloc_S, vTmpV3I);
            il.Emit(OpCodes.Callvirt, glCellToWorld);
            il.Emit(OpCodes.Stloc_S, vC11);

            // cEnd = gridLayout.CellToWorld(new Vector3Int(xMax - 1, yMax - 1, 0));
            il.Emit(OpCodes.Ldloca_S, vTmpV3I);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fXMax);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fYMax);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Call, vec3IntCtor3);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fGridLayout);
            il.Emit(OpCodes.Ldloc_S, vTmpV3I);
            il.Emit(OpCodes.Callvirt, glCellToWorld);
            il.Emit(OpCodes.Stloc_S, vCEnd);

            // halfX = (c11.x - c00.x) * 0.5f; halfY = (c11.y - c00.y) * 0.5f;
            il.Emit(OpCodes.Ldloc_S, vC11);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Ldloc_S, vC00);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldc_R4, 0.5f);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Stloc_S, vHalfX);

            il.Emit(OpCodes.Ldloc_S, vC11);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Ldloc_S, vC00);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldc_R4, 0.5f);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Stloc_S, vHalfY);

            // s0 = mainCam.WorldToScreenPoint(new Vector3((c00.x + halfX + pos.x) * scl.x, (c00.y + halfY + pos.y) * scl.y, 0f));
            il.Emit(OpCodes.Ldloc_0);
            il.Emit(OpCodes.Ldloc_S, vC00);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Ldloc_S, vHalfX);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vPos);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vScl);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldloc_S, vC00);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Ldloc_S, vHalfY);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vPos);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vScl);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Newobj, vec3Ctor3);
            il.Emit(OpCodes.Callvirt, camWorldToScreen);
            il.Emit(OpCodes.Stloc_S, vS0);

            // s1 = mainCam.WorldToScreenPoint(new Vector3((cEnd.x + halfX + pos.x) * scl.x, (cEnd.y + halfY + pos.y) * scl.y, 0f));
            il.Emit(OpCodes.Ldloc_0);
            il.Emit(OpCodes.Ldloc_S, vCEnd);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Ldloc_S, vHalfX);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vPos);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vScl);
            il.Emit(OpCodes.Ldfld, vec3X);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldloc_S, vCEnd);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Ldloc_S, vHalfY);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vPos);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldloc_S, vScl);
            il.Emit(OpCodes.Ldfld, vec3Y);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Newobj, vec3Ctor3);
            il.Emit(OpCodes.Callvirt, camWorldToScreen);
            il.Emit(OpCodes.Stloc_S, vS1);

            // s0x = (int)(s0.x * 100f); s0y = (int)(s0.y * 100f); s1x = (int)(s1.x * 100f); s1y = (int)(s1.y * 100f);
            il.Emit(OpCodes.Ldloc_S, vS0); il.Emit(OpCodes.Ldfld, vec3X); il.Emit(OpCodes.Ldc_R4, 100f); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Stloc_S, vS0x);
            il.Emit(OpCodes.Ldloc_S, vS0); il.Emit(OpCodes.Ldfld, vec3Y); il.Emit(OpCodes.Ldc_R4, 100f); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Stloc_S, vS0y);
            il.Emit(OpCodes.Ldloc_S, vS1); il.Emit(OpCodes.Ldfld, vec3X); il.Emit(OpCodes.Ldc_R4, 100f); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Stloc_S, vS1x);
            il.Emit(OpCodes.Ldloc_S, vS1); il.Emit(OpCodes.Ldfld, vec3Y); il.Emit(OpCodes.Ldc_R4, 100f); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Stloc_S, vS1y);

            // hash = (xMax * 73856093) ^ (yMax * 19349663) ^ (rem * 83492791) ^ (selectedColourID * 26544357) ^ (pixelsColored * 16777619) ^ s0x ^ s0y ^ s1x ^ s1y;
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fXMax); il.Emit(OpCodes.Ldc_I4, 73856093); il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fYMax); il.Emit(OpCodes.Ldc_I4, 19349663); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldloc_2); il.Emit(OpCodes.Ldc_I4, 83492791); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fSelectedColourID); il.Emit(OpCodes.Ldc_I4, 26544357); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fPixelsColored); il.Emit(OpCodes.Ldc_I4, 16777619); il.Emit(OpCodes.Mul); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldloc_S, vS0x); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldloc_S, vS0y); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldloc_S, vS1x); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Ldloc_S, vS1y); il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Stloc_S, vHash);

            // if (!force && hash == PB_LastStateHash) return;
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brtrue, lblDoWrite);
            il.Emit(OpCodes.Ldloc_S, vHash);
            il.Emit(OpCodes.Ldsfld, fldLastStateHash);
            il.Emit(OpCodes.Beq, lblRet);

            il.Append(lblDoWrite);
            il.Emit(OpCodes.Stsfld, fldLastStateHash);

            // StringBuilder sb = new StringBuilder(2048);
            il.Emit(OpCodes.Ldc_I4, 2048);
            il.Emit(OpCodes.Newobj, sbCtorInt);
            il.Emit(OpCodes.Stloc_S, vSb);

            void EmitSbInt(Action loadInt)
            {
                il.Emit(OpCodes.Ldloc_S, vSb);
                loadInt();
                il.Emit(OpCodes.Callvirt, sbAppendInt);
                il.Emit(OpCodes.Pop);
            }
            void EmitSbChar(char ch)
            {
                il.Emit(OpCodes.Ldloc_S, vSb);
                il.Emit(OpCodes.Ldc_I4, (int)ch);
                il.Emit(OpCodes.Callvirt, sbAppendChr);
                il.Emit(OpCodes.Pop);
            }

            EmitSbInt(() => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fXMax); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fYMax); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_1); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_2); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fSelectedColourID); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Call, scrGetW); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Call, scrGetH); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vS0x); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vS0y); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vS1x); }); EmitSbChar(',');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vS1y); }); EmitSbChar('\n');

            // if (selectedColourID > 0 && mainGridValues != null && savedGridValues != null)
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fSelectedColourID); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ble, lblWriteFile);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fMainGridValues); il.Emit(OpCodes.Brfalse, lblWriteFile);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fSavedGridValues); il.Emit(OpCodes.Brfalse, lblWriteFile);

            // for (j = yMax - 1; j >= 0; j--)
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, fYMax); il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Stloc_S, vJ);
            il.Emit(OpCodes.Br, lblJCheck);

            // for (i = 0; i < xMax; i++)
            il.Append(lblJBody);
            il.Emit(OpCodes.Stloc_S, vI);
            il.Emit(OpCodes.Br, lblICheck);

            // if (mainGridValues[i, j] == selectedColourID && savedGridValues[i, j] != selectedColourID)
            il.Append(lblIBody);
            il.Emit(OpCodes.Ldfld, fMainGridValues);
            il.Emit(OpCodes.Ldloc_S, vI);
            il.Emit(OpCodes.Ldloc_S, vJ);
            il.Emit(OpCodes.Call, refInt2DGet);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fSelectedColourID);
            il.Emit(OpCodes.Bne_Un, lblIInc);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fSavedGridValues);
            il.Emit(OpCodes.Ldloc_S, vI);
            il.Emit(OpCodes.Ldloc_S, vJ);
            il.Emit(OpCodes.Call, refInt2DGet);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fSelectedColourID);
            il.Emit(OpCodes.Beq, lblIInc);

            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vI); });
            EmitSbChar(':');
            EmitSbInt(() => { il.Emit(OpCodes.Ldloc_S, vJ); });
            EmitSbChar(';');

            il.Append(lblIInc);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc_S, vI);

            il.Append(lblICheck);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, fXMax);
            il.Emit(OpCodes.Blt, lblIBody);

            il.Emit(OpCodes.Ldloc_S, vJ);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Stloc_S, vJ);

            il.Append(lblJCheck);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Bge, lblJBody);

            // File.WriteAllText(stateFileFull, sb.ToString());
            il.Append(lblWriteFile);
            il.Emit(OpCodes.Ldloc_S, vSb);
            il.Emit(OpCodes.Callvirt, sbToString);
            il.Emit(OpCodes.Call, fileWriteAllRef);

            il.Append(lblRet);

            // Aggiungi le chiamate in PB_SyncFlags, Update e Setup solo se non erano già state iniettate da v3.0
            if (!alreadyHadStateMethod)
            {
                ConvertShortBranchesToFull(mSync.Body);
                ILProcessor ilSyncUp = mSync.Body.GetILProcessor();
                Instruction syncFirst = mSync.Body.Instructions[0];
                ilSyncUp.InsertBefore(syncFirst, ilSyncUp.Create(OpCodes.Ldarg_0));
                ilSyncUp.InsertBefore(syncFirst, ilSyncUp.Create(OpCodes.Ldc_I4_0));
                ilSyncUp.InsertBefore(syncFirst, ilSyncUp.Create(OpCodes.Call, mState));

                ConvertShortBranchesToFull(mUpdate.Body);
                ILProcessor ilUpReq = mUpdate.Body.GetILProcessor();
                Instruction upHead = mUpdate.Body.Instructions[0];
                Instruction[] fastSyncHook =
                {
                    ilUpReq.Create(OpCodes.Ldsfld, fldTick),
                    ilUpReq.Create(OpCodes.Ldc_I4_1),
                    ilUpReq.Create(OpCodes.And),
                    ilUpReq.Create(OpCodes.Brtrue, upHead),
                    ilUpReq.Create(OpCodes.Ldstr, syncReqFull),
                    ilUpReq.Create(OpCodes.Call, fileExistsRef),
                    ilUpReq.Create(OpCodes.Brfalse, upHead),
                    ilUpReq.Create(OpCodes.Ldstr, syncReqFull),
                    ilUpReq.Create(OpCodes.Call, fileDeleteRef),
                    ilUpReq.Create(OpCodes.Ldarg_0),
                    ilUpReq.Create(OpCodes.Ldc_I4_1),
                    ilUpReq.Create(OpCodes.Call, mState)
                };
                foreach (Instruction ins in fastSyncHook)
                    ilUpReq.InsertBefore(upHead, ins);

                ConvertShortBranchesToFull(mSetup.Body);
                ILProcessor ilSetup = mSetup.Body.GetILProcessor();
                Instruction setupLastRet = mSetup.Body.Instructions[mSetup.Body.Instructions.Count - 1];
                ilSetup.InsertBefore(setupLastRet, ilSetup.Create(OpCodes.Ldarg_0));
                ilSetup.InsertBefore(setupLastRet, ilSetup.Create(OpCodes.Ldc_I4_1));
                ilSetup.InsertBefore(setupLastRet, ilSetup.Create(OpCodes.Call, mState));
            }

            asm.Write(tempPath);
        }

        File.Copy(tempPath, dllPath, overwrite: true);
        File.Delete(tempPath);
        return true;
    }

    private static void ConvertShortBranchesToFull(MethodBody body)
    {
        foreach (Instruction ins in body.Instructions)
        {
            if (ins.OpCode == OpCodes.Br_S)           ins.OpCode = OpCodes.Br;
            else if (ins.OpCode == OpCodes.Brfalse_S) ins.OpCode = OpCodes.Brfalse;
            else if (ins.OpCode == OpCodes.Brtrue_S)  ins.OpCode = OpCodes.Brtrue;
            else if (ins.OpCode == OpCodes.Beq_S)     ins.OpCode = OpCodes.Beq;
            else if (ins.OpCode == OpCodes.Bne_Un_S)  ins.OpCode = OpCodes.Bne_Un;
            else if (ins.OpCode == OpCodes.Bge_S)     ins.OpCode = OpCodes.Bge;
            else if (ins.OpCode == OpCodes.Bge_Un_S)  ins.OpCode = OpCodes.Bge_Un;
            else if (ins.OpCode == OpCodes.Bgt_S)     ins.OpCode = OpCodes.Bgt;
            else if (ins.OpCode == OpCodes.Bgt_Un_S)  ins.OpCode = OpCodes.Bgt_Un;
            else if (ins.OpCode == OpCodes.Ble_S)     ins.OpCode = OpCodes.Ble;
            else if (ins.OpCode == OpCodes.Ble_Un_S)  ins.OpCode = OpCodes.Ble_Un;
            else if (ins.OpCode == OpCodes.Blt_S)     ins.OpCode = OpCodes.Blt;
            else if (ins.OpCode == OpCodes.Blt_Un_S)  ins.OpCode = OpCodes.Blt_Un;
            else if (ins.OpCode == OpCodes.Leave_S)   ins.OpCode = OpCodes.Leave;
        }
    }
}
