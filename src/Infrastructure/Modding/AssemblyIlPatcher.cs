using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Patcher IL basato su Mono.Cecil (Hook v3.1 su ClickTest — stack IL verificato).
/// </summary>
internal sealed class AssemblyIlPatcher
{
    private const string FieldNoErrors      = "PB_NoErrors";
    private const string FieldHighlighter   = "PB_Highlighter";
    private const string FieldTick          = "PB_Tick";
    private const string FieldLastStateHash = "PB_LastStateHash";
    private const string FieldHookV31       = "PB_HookV31";
    private const string FieldHookV40       = "PB_HookV40";
    private const string FieldHookV41       = "PB_HookV41";
    private const string FieldHookV42         = "PB_HookV42";
    private const string FieldHookV43         = "PB_HookV43";
    private const string FieldHookV44         = "PB_HookV44";
    private const string FieldHookV45         = "PB_HookV45";
    private const string FieldHookV46         = "PB_HookV46";
    private const string FieldHookV47         = "PB_HookV47";
    private const string FieldHookV48         = "PB_HookV48";
    private const string FieldEngineMode      = "PB_EngineMode";
    private const string FieldEngineBudget    = "PB_EngineBudget";
    private const string FieldBrushRadius     = "PB_BrushRadius";
    private const string FieldFocusIdx        = "PB_FocusIdx";
    private const string FieldHighlightStyle  = "PB_HighlightStyle";
    private const string MethodSyncFlags      = "PB_SyncFlags";
    private const string MethodExportState    = "PB_ExportFullState";
    private const string MethodInEngineStep   = "PB_InEngineStep";
    private const string MethodApplyBrush     = "PB_ApplyBrush";
    private const string MethodFocusMissing   = "PB_FocusMissingPixel";
    private const string MethodGetHighColor   = "PB_GetHighlightColor";
    private const string MethodColorDistSq    = "PB_ColorDistSq";
    private const string MethodColorSat       = "PB_ColorSat";
    private const string MethodRefreshAdapt   = "PB_RefreshAdaptiveNeighbors";
    private const string MethodReadSeasonal   = "PB_ReadSeasonalOverride";

    private const string FlagFileNoErrors       = GameStateIpcBridge.FlagFileNoErrors;
    private const string FlagFileHighlighter    = GameStateIpcBridge.FlagFileHighlighter;
    private const string FlagFileSyncReq        = GameStateIpcBridge.FlagFileSyncReq;
    private const string StateFileName          = GameStateIpcBridge.StateFileName;
    private const string EngineCmdFileName      = GameStateIpcBridge.EngineCmdFileName;
    private const string BrushCfgFileName       = GameStateIpcBridge.BrushCfgFileName;
    private const string FocusReqFileName       = GameStateIpcBridge.FocusReqFileName;
    private const string HighlightStyleFileName = GameStateIpcBridge.HighlightStyleFileName;
    private const string SeasonalCfgFileName    = GameStateIpcBridge.SeasonalCfgFileName;

    private readonly SteamGameLocator _locator;

    public AssemblyIlPatcher(SteamGameLocator locator)
    {
        _locator = locator;
    }

    public bool IsHookV1Installed(string managedDir)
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

    public bool IsHookV3Installed(string managedDir)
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

    public bool IsHookV4Installed(string managedDir)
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
                   clickTest.Fields.Any(f => f.Name == FieldHookV40) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV41) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV42) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV43) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV44) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV45) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV46) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV47) &&
                   clickTest.Fields.Any(f => f.Name == FieldHookV48) &&
                   clickTest.Methods.Any(m => m.Name == MethodSyncFlags) &&
                   clickTest.Methods.Any(m => m.Name == MethodExportState) &&
                   clickTest.Methods.Any(m => m.Name == MethodInEngineStep) &&
                   clickTest.Methods.Any(m => m.Name == MethodApplyBrush) &&
                   clickTest.Methods.Any(m => m.Name == MethodFocusMissing) &&
                   clickTest.Methods.Any(m => m.Name == MethodGetHighColor) &&
                   clickTest.Methods.Any(m => m.Name == MethodRefreshAdapt) &&
                   clickTest.Methods.Any(m => m.Name == MethodReadSeasonal);
        }
        catch
        {
            return false;
        }
    }

    public bool InstallOrUpgradeIlHook(string managedDir, out string errorMsg, bool checkGameRunning = true)
    {
        errorMsg = string.Empty;

        if (checkGameRunning && _locator.IsGameRunning())
        {
            errorMsg = "Il gioco è attualmente aperto.";
            return false;
        }

        string dllPath      = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string cleanBackup  = Path.Combine(managedDir, "Assembly-CSharp_PixelBot_Clean.dll");
        string legacyBackup = Path.Combine(managedDir, "Assembly-CSharp_BACKUP.dll");
        string tempPath     = Path.Combine(managedDir, "Assembly-CSharp_PATCHED.dll");

        if (IsHookV4Installed(managedDir))
            return true;

        bool hasAnyHook = HasAnyPixelBotHook(dllPath);
        if (!hasAnyHook)
        {
            // DLL pulita (prima installazione o nuovo aggiornamento Steam): aggiorna sempre il backup pulito!
            File.Copy(dllPath, cleanBackup, overwrite: true);
            if (!File.Exists(legacyBackup))
                File.Copy(dllPath, legacyBackup, overwrite: false);
        }
        else if (!File.Exists(cleanBackup))
        {
            File.Copy(dllPath, cleanBackup, overwrite: false);
        }

        string sourceDll = File.Exists(cleanBackup) ? cleanBackup : dllPath;

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDir);

        var readerParams = new ReaderParameters
        {
            AssemblyResolver = resolver,
            ReadWrite = false,
            InMemory = true
        };

        using (var asm = AssemblyDefinition.ReadAssembly(sourceDll, readerParams))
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

            bool hasV1 = clickTest.Fields.Any(f => f.Name == FieldNoErrors) &&
                         clickTest.Fields.Any(f => f.Name == FieldHighlighter) &&
                         clickTest.Methods.Any(m => m.Name == MethodSyncFlags);

            // â”€â”€ A. INSTALLA HOOK BASE V1 (se non giÃ  presente) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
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

            // â”€â”€ B. INSTALLA / RIPARA HOOK V3.1: PB_ExportFullState(bool force) â”€â”€
            // Se esiste giÃ  una versione precedente di PB_ExportFullState (es. v3.0), ne riscriviamo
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

            // Aggiungi le chiamate in PB_SyncFlags, Update e Setup solo se non erano giÃ  state iniettate da v3.0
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

            // ── C. INSTALLA / AGGIORNA HOOK V4.0 (MOTORE IN-ENGINE MOUSE LIBERO) ────
            FieldDefinition fldHighRef = clickTest.Fields.First(f => f.Name == FieldHighlighter);
            FieldDefinition? fldHookV40 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV40);
            if (fldHookV40 == null)
            {
                fldHookV40 = new FieldDefinition(FieldHookV40, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV40);
            }

            FieldDefinition? fldHookV41 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV41);
            if (fldHookV41 == null)
            {
                fldHookV41 = new FieldDefinition(FieldHookV41, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV41);
            }

            FieldDefinition? fldHookV42 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV42);
            if (fldHookV42 == null)
            {
                fldHookV42 = new FieldDefinition(FieldHookV42, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV42);
            }

            FieldDefinition? fldHookV43 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV43);
            if (fldHookV43 == null)
            {
                fldHookV43 = new FieldDefinition(FieldHookV43, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV43);
            }

            FieldDefinition? fldHighStyle = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHighlightStyle);
            if (fldHighStyle == null)
            {
                fldHighStyle = new FieldDefinition(FieldHighlightStyle, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldHighStyle);
            }

            FieldDefinition? fldEngMode = clickTest.Fields.FirstOrDefault(f => f.Name == FieldEngineMode);
            if (fldEngMode == null)
            {
                fldEngMode = new FieldDefinition(FieldEngineMode, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldEngMode);
            }

            FieldDefinition? fldEngBudget = clickTest.Fields.FirstOrDefault(f => f.Name == FieldEngineBudget);
            if (fldEngBudget == null)
            {
                fldEngBudget = new FieldDefinition(FieldEngineBudget, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldEngBudget);
            }

            FieldDefinition? fldBrushRadius = clickTest.Fields.FirstOrDefault(f => f.Name == FieldBrushRadius);
            if (fldBrushRadius == null)
            {
                fldBrushRadius = new FieldDefinition(FieldBrushRadius, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldBrushRadius);
            }

            FieldDefinition? fldFocusIdx = clickTest.Fields.FirstOrDefault(f => f.Name == FieldFocusIdx);
            if (fldFocusIdx == null)
            {
                fldFocusIdx = new FieldDefinition(FieldFocusIdx, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Int32);
                clickTest.Fields.Add(fldFocusIdx);
            }

            // Crea subito il metodo PB_FocusMissingPixel così PB_InEngineStep può chiamarlo
            MethodDefinition? existingFocus = clickTest.Methods.FirstOrDefault(m => m.Name == MethodFocusMissing);
            MethodDefinition mFocus = existingFocus ?? new MethodDefinition(MethodFocusMissing, MethodAttributes.Public, mod.TypeSystem.Void);
            if (existingFocus == null)
                clickTest.Methods.Add(mFocus);

            MethodReference fileReadAllRef = mod.ImportReference(fileType.Methods.First(m => m.Name == "ReadAllText" && m.Parameters.Count == 1));
            TypeDefinition int32Type = mscor.MainModule.GetType("System.Int32");
            MethodReference intTryParseRef = mod.ImportReference(int32Type.Methods.First(m => m.Name == "TryParse" && m.Parameters.Count == 2));

            TypeDefinition appType = unityCore.MainModule.GetType("UnityEngine.Application");
            MethodReference appSetRunInBg = mod.ImportReference(appType.Methods.First(m => m.Name == "set_runInBackground" && m.Parameters.Count == 1));

            MethodReference objOpEq = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.DeclaringType.Name == "Object" && mr.Name == "op_Equality").Operand;
            MethodReference objOpNeq = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.DeclaringType.Name == "Object" && mr.Name == "op_Inequality").Operand;
            MethodReference refFindGif = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "FindObjectOfType" && mr.FullName.Contains("GifTracker")).Operand;
            MethodReference refVec2IntCtor = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference mr && mr.DeclaringType.Name == "Vector2Int").Operand;
            MethodReference refGifAddPos = (MethodReference)mCastRay.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "AddPosition").Operand;
            FieldReference refCrossPixelCount = (FieldReference)mCastRay.Body.Instructions
                .First(i => i.Operand is FieldReference fr && fr.Name == "pixelCount").Operand;

            FieldDefinition fGameOver          = clickTest.Fields.First(f => f.Name == "gameOver");
            FieldDefinition fInitialised       = clickTest.Fields.First(f => f.Name == "initialised");
            FieldDefinition fTotalCompleteCnt  = clickTest.Fields.First(f => f.Name == "totalCompleteCount");
            FieldDefinition fEditedThisFrame   = clickTest.Fields.First(f => f.Name == "editedTilesThisFrame");
            FieldDefinition fGif               = clickTest.Fields.First(f => f.Name == "gif");

            MethodDefinition? existingEng = clickTest.Methods.FirstOrDefault(m => m.Name == MethodInEngineStep);
            bool alreadyHadEngineMethod = existingEng != null;
            MethodDefinition mEng = existingEng ?? new MethodDefinition(MethodInEngineStep, MethodAttributes.Public, mod.TypeSystem.Void);
            if (!alreadyHadEngineMethod)
                clickTest.Methods.Add(mEng);

            mEng.Body.Instructions.Clear();
            mEng.Body.Variables.Clear();
            mEng.Body.ExceptionHandlers.Clear();
            mEng.Body.InitLocals = true;

            var vCmd      = new VariableDefinition(mod.TypeSystem.Int32); // 0
            var vTargetId = new VariableDefinition(mod.TypeSystem.Int32); // 1
            var vDone     = new VariableDefinition(mod.TypeSystem.Int32); // 2
            var vEj       = new VariableDefinition(mod.TypeSystem.Int32); // 3
            var vEi       = new VariableDefinition(mod.TypeSystem.Int32); // 4
            var vMv       = new VariableDefinition(mod.TypeSystem.Int32); // 5
            var vC        = new VariableDefinition(mod.TypeSystem.Int32); // 6
            mEng.Body.Variables.Add(vCmd);
            mEng.Body.Variables.Add(vTargetId);
            mEng.Body.Variables.Add(vDone);
            mEng.Body.Variables.Add(vEj);
            mEng.Body.Variables.Add(vEi);
            mEng.Body.Variables.Add(vMv);
            mEng.Body.Variables.Add(vC);

            string engineCmdFull  = Path.Combine(managedDir, EngineCmdFileName);
            string brushCfgFull   = Path.Combine(managedDir, BrushCfgFileName);
            string focusReqFull   = Path.Combine(managedDir, FocusReqFileName);
            string highStyleFull  = Path.Combine(managedDir, HighlightStyleFileName);
            ILProcessor ilE = mEng.Body.GetILProcessor();

            Instruction lblHighStyleChk = ilE.Create(OpCodes.Ldstr, highStyleFull);
            Instruction lblHighStyleDef = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblHighStyleApply = ilE.Create(OpCodes.Ldloc_0);
            Instruction lblBrushCheck   = ilE.Create(OpCodes.Ldstr, brushCfgFull);
            Instruction lblBrushZero    = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblCmdMode2     = ilE.Create(OpCodes.Ldc_I4_2);
            Instruction lblCmdMissing   = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblAfterCmdSync = ilE.Create(OpCodes.Ldsfld, fldEngMode);
            Instruction lblFindNextCol  = ilE.Create(OpCodes.Ldsfld, fldEngMode);
            Instruction lblScanBody     = ilE.Create(OpCodes.Ldarg_0);
            Instruction lblScanInc      = ilE.Create(OpCodes.Ldloc_S, vC);
            Instruction lblScanCheck    = ilE.Create(OpCodes.Ldloc_S, vC);
            Instruction lblHaveTarget   = ilE.Create(OpCodes.Ldarg_0);
            Instruction lblGifOk        = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblEjBody       = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblEiBody       = ilE.Create(OpCodes.Ldarg_0);
            Instruction lblEiSkipGif    = ilE.Create(OpCodes.Ldarg_0);
            Instruction lblEiInc        = ilE.Create(OpCodes.Ldloc_S, vEi);
            Instruction lblEiCheck      = ilE.Create(OpCodes.Ldloc_S, vEi);
            Instruction lblEjDec        = ilE.Create(OpCodes.Ldloc_S, vEj);
            Instruction lblEjCheck      = ilE.Create(OpCodes.Ldloc_S, vEj);
            Instruction lblPostSweep    = ilE.Create(OpCodes.Ldsfld, fldEngMode);
            Instruction lblStopAndClean = ilE.Create(OpCodes.Ldc_I4_0);
            Instruction lblSkipDelCmd   = ilE.Create(OpCodes.Ldarg_0);
            Instruction lblEngRet       = ilE.Create(OpCodes.Ret);

            // 1. Sincronizza pb_focus.req, pb_highlight_style.cfg, pb_brush.cfg e pb_engine.cmd ogni 8 frame
            ilE.Emit(OpCodes.Ldsfld, fldTick);
            ilE.Emit(OpCodes.Ldc_I4_7);
            ilE.Emit(OpCodes.And);
            ilE.Emit(OpCodes.Brtrue, lblAfterCmdSync);

            // 1.0 Controlla richiesta Trova Pixel Mancante (pb_focus.req)
            ilE.Emit(OpCodes.Ldstr, focusReqFull);
            ilE.Emit(OpCodes.Call, fileExistsRef);
            ilE.Emit(OpCodes.Brfalse, lblHighStyleChk);
            ilE.Emit(OpCodes.Ldstr, focusReqFull);
            ilE.Emit(OpCodes.Call, fileDeleteRef);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Call, mFocus);

            // 1.0b Legge pb_highlight_style.cfg -> PB_HighlightStyle (0..5) e aggiorna live se cambiato
            ilE.Append(lblHighStyleChk);
            ilE.Emit(OpCodes.Call, fileExistsRef);
            ilE.Emit(OpCodes.Brfalse, lblHighStyleDef);

            ilE.Emit(OpCodes.Ldstr, highStyleFull);
            ilE.Emit(OpCodes.Call, fileReadAllRef);
            ilE.Emit(OpCodes.Ldloca_S, vCmd);
            ilE.Emit(OpCodes.Call, intTryParseRef);
            ilE.Emit(OpCodes.Brfalse, lblHighStyleDef);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Blt, lblHighStyleDef);
            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4_5);
            ilE.Emit(OpCodes.Bgt, lblHighStyleDef);
            ilE.Emit(OpCodes.Br, lblHighStyleApply);

            ilE.Append(lblHighStyleDef);
            ilE.Emit(OpCodes.Stloc_0);

            ilE.Append(lblHighStyleApply);
            ilE.Emit(OpCodes.Ldsfld, fldHighStyle);
            ilE.Emit(OpCodes.Beq, lblBrushCheck);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Stsfld, fldHighStyle);
            ilE.Emit(OpCodes.Ldsfld, fldHighRef);
            ilE.Emit(OpCodes.Brfalse, lblBrushCheck);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fInitialised);
            ilE.Emit(OpCodes.Brfalse, lblBrushCheck);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Call, mUpdateGrayscale);

            // 1a. Legge pb_brush.cfg -> PB_BrushRadius (0..2)
            ilE.Append(lblBrushCheck);
            ilE.Emit(OpCodes.Call, fileExistsRef);
            ilE.Emit(OpCodes.Brfalse, lblBrushZero);

            ilE.Emit(OpCodes.Ldstr, brushCfgFull);
            ilE.Emit(OpCodes.Call, fileReadAllRef);
            ilE.Emit(OpCodes.Ldloca_S, vCmd);
            ilE.Emit(OpCodes.Call, intTryParseRef);
            ilE.Emit(OpCodes.Brfalse, lblBrushZero);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblBrushZero);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4_2);
            ilE.Emit(OpCodes.Bgt, lblBrushZero);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Stsfld, fldBrushRadius);
            Instruction lblCheckEngineFile = ilE.Create(OpCodes.Ldstr, engineCmdFull);
            ilE.Emit(OpCodes.Br, lblCheckEngineFile);

            ilE.Append(lblBrushZero);
            ilE.Emit(OpCodes.Stsfld, fldBrushRadius);

            // 1b. Legge pb_engine.cmd -> PB_EngineMode / PB_EngineBudget
            ilE.Append(lblCheckEngineFile);
            ilE.Emit(OpCodes.Call, fileExistsRef);
            ilE.Emit(OpCodes.Brfalse, lblCmdMissing);

            ilE.Emit(OpCodes.Ldstr, engineCmdFull);
            ilE.Emit(OpCodes.Call, fileReadAllRef);
            ilE.Emit(OpCodes.Ldloca_S, vCmd);
            ilE.Emit(OpCodes.Call, intTryParseRef);
            ilE.Emit(OpCodes.Brfalse, lblCmdMissing);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblCmdMissing);

            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4, 1000000);
            ilE.Emit(OpCodes.Bge, lblCmdMode2);

            // Mode 1: disegno intero
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Stsfld, fldEngMode);
            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Stsfld, fldEngBudget);
            ilE.Emit(OpCodes.Br, lblAfterCmdSync);

            // Mode 2: solo colore attivo
            ilE.Append(lblCmdMode2);
            ilE.Emit(OpCodes.Stsfld, fldEngMode);
            ilE.Emit(OpCodes.Ldloc_0);
            ilE.Emit(OpCodes.Ldc_I4, 1000000);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Stsfld, fldEngBudget);
            ilE.Emit(OpCodes.Br, lblAfterCmdSync);

            // Nessun comando attivo
            ilE.Append(lblCmdMissing);
            ilE.Emit(OpCodes.Stsfld, fldEngMode);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Stsfld, fldEngBudget);

            // 2. Guardie di esecuzione
            ilE.Append(lblAfterCmdSync);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblEngRet);

            ilE.Emit(OpCodes.Ldsfld, fldEngBudget);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fGameOver);
            ilE.Emit(OpCodes.Brtrue, lblStopAndClean);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fInitialised);
            ilE.Emit(OpCodes.Brfalse, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fCrossLevel);
            ilE.Emit(OpCodes.Brfalse, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Brfalse, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fMainGridValues);
            ilE.Emit(OpCodes.Brfalse, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilE.Emit(OpCodes.Brfalse, lblEngRet);

            // Permetti a Unity di lavorare in background anche con Alt+Tab
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Call, appSetRunInBg);

            // 3. Verifica colore attivo (vTargetId = this.selectedColourID)
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fSelectedColourID);
            ilE.Emit(OpCodes.Stloc_1);

            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblFindNextCol);

            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldlen);
            ilE.Emit(OpCodes.Conv_I4);
            ilE.Emit(OpCodes.Bgt, lblFindNextCol);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Ldelem_I4);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Bgt, lblHaveTarget);

            // Colore attivo finito: se mode == 2 stop, se mode == 1 cerca il prossimo colore > 0
            ilE.Append(lblFindNextCol);
            ilE.Emit(OpCodes.Ldc_I4_2);
            ilE.Emit(OpCodes.Beq, lblStopAndClean);

            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Stloc_S, vC);
            ilE.Emit(OpCodes.Br, lblScanCheck);

            ilE.Append(lblScanBody);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldloc_S, vC);
            ilE.Emit(OpCodes.Ldelem_I4);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Ble, lblScanInc);

            // Trovato prossimo colore: vTargetId = vC + 1; selectedColourID = vTargetId; UpdateGrayscale();
            ilE.Emit(OpCodes.Ldloc_S, vC);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stloc_1);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Stfld, fSelectedColourID);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Call, mUpdateGrayscale);
            ilE.Emit(OpCodes.Br, lblHaveTarget);

            ilE.Append(lblScanInc);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stloc_S, vC);

            ilE.Append(lblScanCheck);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldlen);
            ilE.Emit(OpCodes.Conv_I4);
            ilE.Emit(OpCodes.Blt, lblScanBody);

            // Nessun colore rimasto -> stop e pulizia
            ilE.Emit(OpCodes.Br, lblStopAndClean);

            // 4. Assicura GifTracker per animazione finale
            ilE.Append(lblHaveTarget);
            ilE.Emit(OpCodes.Ldfld, fGif);
            ilE.Emit(OpCodes.Ldnull);
            ilE.Emit(OpCodes.Call, objOpEq);
            ilE.Emit(OpCodes.Brfalse, lblGifOk);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Call, refFindGif);
            ilE.Emit(OpCodes.Stfld, fGif);

            // 5. Scansione griglia top->bottom fino a PB_EngineBudget pixel per frame
            ilE.Append(lblGifOk);
            ilE.Emit(OpCodes.Stloc_2); // vDone = 0

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fYMax);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Stloc_3); // vEj = yMax - 1
            ilE.Emit(OpCodes.Br, lblEjCheck);

            ilE.Append(lblEjBody);
            ilE.Emit(OpCodes.Stloc_S, vEi); // vEi = 0
            ilE.Emit(OpCodes.Br, lblEiCheck);

            // int vMv = mainGridValues[vEi, vEj];
            ilE.Append(lblEiBody);
            ilE.Emit(OpCodes.Ldfld, fMainGridValues);
            ilE.Emit(OpCodes.Ldloc_S, vEi);
            ilE.Emit(OpCodes.Ldloc_3);
            ilE.Emit(OpCodes.Call, refInt2DGet);
            ilE.Emit(OpCodes.Stloc_S, vMv);

            ilE.Emit(OpCodes.Ldloc_S, vMv);
            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Bne_Un, lblEiInc);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilE.Emit(OpCodes.Ldloc_S, vEi);
            ilE.Emit(OpCodes.Ldloc_3);
            ilE.Emit(OpCodes.Call, refInt2DGet);
            ilE.Emit(OpCodes.Ldloc_S, vMv);
            ilE.Emit(OpCodes.Beq, lblEiInc);

            // Colorazione nativa completa della cella (vEi, vEj):
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fPixelsColored);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stfld, fPixelsColored);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fTotalCompleteCnt);
            ilE.Emit(OpCodes.Ldc_R4, 1f);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stfld, fTotalCompleteCnt);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilE.Emit(OpCodes.Ldloc_S, vEi);
            ilE.Emit(OpCodes.Ldloc_3);
            ilE.Emit(OpCodes.Ldloc_S, vMv);
            ilE.Emit(OpCodes.Call, refInt2DSet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldloc_S, vEi);
            ilE.Emit(OpCodes.Ldloc_3);
            ilE.Emit(OpCodes.Call, mSetSingleCell);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fGif);
            ilE.Emit(OpCodes.Ldnull);
            ilE.Emit(OpCodes.Call, objOpNeq);
            ilE.Emit(OpCodes.Brfalse, lblEiSkipGif);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fGif);
            ilE.Emit(OpCodes.Ldloc_S, vEi);
            ilE.Emit(OpCodes.Ldloc_3);
            ilE.Emit(OpCodes.Newobj, refVec2IntCtor);
            ilE.Emit(OpCodes.Callvirt, refGifAddPos);

            ilE.Append(lblEiSkipGif);
            ilE.Emit(OpCodes.Ldfld, fCrossLevel);
            ilE.Emit(OpCodes.Dup);
            ilE.Emit(OpCodes.Ldfld, refCrossPixelCount);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Conv_I8);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stfld, refCrossPixelCount);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldloc_S, vMv);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Ldelema, mod.TypeSystem.Int32);
            ilE.Emit(OpCodes.Dup);
            ilE.Emit(OpCodes.Ldind_I4);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Stind_I4);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Stfld, fEditedThisFrame);

            ilE.Emit(OpCodes.Ldloc_2);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stloc_2);

            ilE.Append(lblEiInc);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Add);
            ilE.Emit(OpCodes.Stloc_S, vEi);

            ilE.Append(lblEiCheck);
            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fXMax);
            ilE.Emit(OpCodes.Bge, lblEjDec);
            ilE.Emit(OpCodes.Ldloc_2);
            ilE.Emit(OpCodes.Ldsfld, fldEngBudget);
            ilE.Emit(OpCodes.Blt, lblEiBody);

            ilE.Append(lblEjDec);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Stloc_3);

            ilE.Append(lblEjCheck);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Blt, lblPostSweep);
            ilE.Emit(OpCodes.Ldloc_2);
            ilE.Emit(OpCodes.Ldsfld, fldEngBudget);
            ilE.Emit(OpCodes.Blt, lblEjBody);

            // 6. Se mode == 2 e il colore attivo è appena finito, pulisci subito
            ilE.Append(lblPostSweep);
            ilE.Emit(OpCodes.Ldc_I4_2);
            ilE.Emit(OpCodes.Bne_Un, lblEngRet);

            ilE.Emit(OpCodes.Ldarg_0);
            ilE.Emit(OpCodes.Ldfld, fColourCounts);
            ilE.Emit(OpCodes.Ldloc_1);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Sub);
            ilE.Emit(OpCodes.Ldelem_I4);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Bgt, lblEngRet);

            // 7. Stop e pulizia pb_engine.cmd + export immediato dello stato
            ilE.Append(lblStopAndClean);
            ilE.Emit(OpCodes.Stsfld, fldEngMode);
            ilE.Emit(OpCodes.Ldc_I4_0);
            ilE.Emit(OpCodes.Stsfld, fldEngBudget);

            ilE.Emit(OpCodes.Ldstr, engineCmdFull);
            ilE.Emit(OpCodes.Call, fileExistsRef);
            ilE.Emit(OpCodes.Brfalse, lblSkipDelCmd);

            ilE.Emit(OpCodes.Ldstr, engineCmdFull);
            ilE.Emit(OpCodes.Call, fileDeleteRef);

            ilE.Append(lblSkipDelCmd);
            ilE.Emit(OpCodes.Ldc_I4_1);
            ilE.Emit(OpCodes.Call, mState);

            ilE.Append(lblEngRet);

            if (!alreadyHadEngineMethod)
            {
                ConvertShortBranchesToFull(mUpdate.Body);
                ILProcessor ilUpEng = mUpdate.Body.GetILProcessor();
                Instruction upFirst = mUpdate.Body.Instructions[0];
                ilUpEng.InsertBefore(upFirst, ilUpEng.Create(OpCodes.Ldarg_0));
                ilUpEng.InsertBefore(upFirst, ilUpEng.Create(OpCodes.Call, mEng));
            }

            // ── D. INSTALLA / AGGIORNA HOOK V4.1 (PENNELLO LARGO 3x3 / 5x5) ────────
            MethodDefinition? existingBrush = clickTest.Methods.FirstOrDefault(m => m.Name == MethodApplyBrush);
            bool alreadyHadBrushMethod = existingBrush != null;
            MethodDefinition mBrush = existingBrush ?? new MethodDefinition(MethodApplyBrush, MethodAttributes.Public, mod.TypeSystem.Void);
            if (!alreadyHadBrushMethod)
            {
                mBrush.Parameters.Add(new ParameterDefinition("cx", ParameterAttributes.None, mod.TypeSystem.Int32));
                mBrush.Parameters.Add(new ParameterDefinition("cy", ParameterAttributes.None, mod.TypeSystem.Int32));
                clickTest.Methods.Add(mBrush);
            }

            mBrush.Body.Instructions.Clear();
            mBrush.Body.Variables.Clear();
            mBrush.Body.ExceptionHandlers.Clear();
            mBrush.Body.InitLocals = true;

            var bR      = new VariableDefinition(mod.TypeSystem.Int32); // 0
            var bTarget = new VariableDefinition(mod.TypeSystem.Int32); // 1
            var bDy     = new VariableDefinition(mod.TypeSystem.Int32); // 2
            var bNy     = new VariableDefinition(mod.TypeSystem.Int32); // 3
            var bDx     = new VariableDefinition(mod.TypeSystem.Int32); // 4
            var bNx     = new VariableDefinition(mod.TypeSystem.Int32); // 5
            var bMv     = new VariableDefinition(mod.TypeSystem.Int32); // 6
            mBrush.Body.Variables.Add(bR);
            mBrush.Body.Variables.Add(bTarget);
            mBrush.Body.Variables.Add(bDy);
            mBrush.Body.Variables.Add(bNy);
            mBrush.Body.Variables.Add(bDx);
            mBrush.Body.Variables.Add(bNx);
            mBrush.Body.Variables.Add(bMv);

            ILProcessor ilB = mBrush.Body.GetILProcessor();

            Instruction bGifOk   = ilB.Create(OpCodes.Ldloc_0);
            Instruction bDyBody  = ilB.Create(OpCodes.Ldarg_2);
            Instruction bDxBody  = ilB.Create(OpCodes.Ldloc_S, bDx);
            Instruction bDxNot0  = ilB.Create(OpCodes.Ldarg_1);
            Instruction bSkipGif = ilB.Create(OpCodes.Ldarg_0);
            Instruction bDxInc   = ilB.Create(OpCodes.Ldloc_S, bDx);
            Instruction bDxCheck = ilB.Create(OpCodes.Ldloc_S, bDx);
            Instruction bDyInc   = ilB.Create(OpCodes.Ldloc_2);
            Instruction bDyCheck = ilB.Create(OpCodes.Ldloc_2);
            Instruction bRet     = ilB.Create(OpCodes.Ret);

            // int r = PB_BrushRadius; if (r <= 0 || gameOver || ...) return;
            ilB.Emit(OpCodes.Ldsfld, fldBrushRadius);
            ilB.Emit(OpCodes.Stloc_0);
            ilB.Emit(OpCodes.Ldloc_0);
            ilB.Emit(OpCodes.Ldc_I4_0);
            ilB.Emit(OpCodes.Ble, bRet);

            ilB.Emit(OpCodes.Ldarg_0); ilB.Emit(OpCodes.Ldfld, fGameOver);        ilB.Emit(OpCodes.Brtrue, bRet);
            ilB.Emit(OpCodes.Ldarg_0); ilB.Emit(OpCodes.Ldfld, fCrossLevel);      ilB.Emit(OpCodes.Brfalse, bRet);
            ilB.Emit(OpCodes.Ldarg_0); ilB.Emit(OpCodes.Ldfld, fColourCounts);    ilB.Emit(OpCodes.Brfalse, bRet);
            ilB.Emit(OpCodes.Ldarg_0); ilB.Emit(OpCodes.Ldfld, fMainGridValues);  ilB.Emit(OpCodes.Brfalse, bRet);
            ilB.Emit(OpCodes.Ldarg_0); ilB.Emit(OpCodes.Ldfld, fSavedGridValues); ilB.Emit(OpCodes.Brfalse, bRet);

            // int target = this.selectedColourID;
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fSelectedColourID);
            ilB.Emit(OpCodes.Stloc_1);
            ilB.Emit(OpCodes.Ldloc_1);
            ilB.Emit(OpCodes.Ldc_I4_0);
            ilB.Emit(OpCodes.Ble, bRet);
            ilB.Emit(OpCodes.Ldloc_1);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fColourCounts);
            ilB.Emit(OpCodes.Ldlen);
            ilB.Emit(OpCodes.Conv_I4);
            ilB.Emit(OpCodes.Bgt, bRet);

            // Ensure gif
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fGif);
            ilB.Emit(OpCodes.Ldnull);
            ilB.Emit(OpCodes.Call, objOpEq);
            ilB.Emit(OpCodes.Brfalse, bGifOk);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Call, refFindGif);
            ilB.Emit(OpCodes.Stfld, fGif);

            // for (dy = -r; dy <= r; dy++)
            ilB.Append(bGifOk);
            ilB.Emit(OpCodes.Neg);
            ilB.Emit(OpCodes.Stloc_2);
            ilB.Emit(OpCodes.Br, bDyCheck);

            // ny = cy + dy; if (ny < 0 || ny >= yMax) continue;
            ilB.Append(bDyBody);
            ilB.Emit(OpCodes.Ldloc_2);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stloc_3);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Ldc_I4_0);
            ilB.Emit(OpCodes.Blt, bDyInc);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fYMax);
            ilB.Emit(OpCodes.Bge, bDyInc);

            // for (dx = -r; dx <= r; dx++)
            ilB.Emit(OpCodes.Ldloc_0);
            ilB.Emit(OpCodes.Neg);
            ilB.Emit(OpCodes.Stloc_S, bDx);
            ilB.Emit(OpCodes.Br, bDxCheck);

            // if (dx == 0 && dy == 0) continue;
            ilB.Append(bDxBody);
            ilB.Emit(OpCodes.Brtrue, bDxNot0);
            ilB.Emit(OpCodes.Ldloc_2);
            ilB.Emit(OpCodes.Brfalse, bDxInc);

            // nx = cx + dx; if (nx < 0 || nx >= xMax) continue;
            ilB.Append(bDxNot0);
            ilB.Emit(OpCodes.Ldloc_S, bDx);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldc_I4_0);
            ilB.Emit(OpCodes.Blt, bDxInc);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fXMax);
            ilB.Emit(OpCodes.Bge, bDxInc);

            // mv = mainGridValues[nx, ny]; if (mv != target || savedGridValues[nx, ny] == mv) continue;
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fMainGridValues);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Call, refInt2DGet);
            ilB.Emit(OpCodes.Stloc_S, bMv);

            ilB.Emit(OpCodes.Ldloc_S, bMv);
            ilB.Emit(OpCodes.Ldloc_1);
            ilB.Emit(OpCodes.Bne_Un, bDxInc);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Call, refInt2DGet);
            ilB.Emit(OpCodes.Ldloc_S, bMv);
            ilB.Emit(OpCodes.Beq, bDxInc);

            // Color cell (nx, ny) natively
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fPixelsColored);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stfld, fPixelsColored);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fTotalCompleteCnt);
            ilB.Emit(OpCodes.Ldc_R4, 1f);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stfld, fTotalCompleteCnt);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Ldloc_S, bMv);
            ilB.Emit(OpCodes.Call, refInt2DSet);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Call, mSetSingleCell);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fGif);
            ilB.Emit(OpCodes.Ldnull);
            ilB.Emit(OpCodes.Call, objOpNeq);
            ilB.Emit(OpCodes.Brfalse, bSkipGif);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fGif);
            ilB.Emit(OpCodes.Ldloc_S, bNx);
            ilB.Emit(OpCodes.Ldloc_3);
            ilB.Emit(OpCodes.Newobj, refVec2IntCtor);
            ilB.Emit(OpCodes.Callvirt, refGifAddPos);

            ilB.Append(bSkipGif);
            ilB.Emit(OpCodes.Ldfld, fCrossLevel);
            ilB.Emit(OpCodes.Dup);
            ilB.Emit(OpCodes.Ldfld, refCrossPixelCount);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Conv_I8);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stfld, refCrossPixelCount);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldfld, fColourCounts);
            ilB.Emit(OpCodes.Ldloc_S, bMv);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Sub);
            ilB.Emit(OpCodes.Ldelema, mod.TypeSystem.Int32);
            ilB.Emit(OpCodes.Dup);
            ilB.Emit(OpCodes.Ldind_I4);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Sub);
            ilB.Emit(OpCodes.Stind_I4);

            ilB.Emit(OpCodes.Ldarg_0);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Stfld, fEditedThisFrame);

            ilB.Append(bDxInc);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stloc_S, bDx);

            ilB.Append(bDxCheck);
            ilB.Emit(OpCodes.Ldloc_0);
            ilB.Emit(OpCodes.Ble, bDxBody);

            ilB.Append(bDyInc);
            ilB.Emit(OpCodes.Ldc_I4_1);
            ilB.Emit(OpCodes.Add);
            ilB.Emit(OpCodes.Stloc_2);

            ilB.Append(bDyCheck);
            ilB.Emit(OpCodes.Ldloc_0);
            ilB.Emit(OpCodes.Ble, bDyBody);

            ilB.Append(bRet);

            // Inietta la chiamata this.PB_ApplyBrush(V_1.x, V_1.y) in CastRay subito dopo il bounds check su yMax
            if (!alreadyHadBrushMethod)
            {
                ConvertShortBranchesToFull(mCastRay.Body);
                MethodReference refVec3IntGetX = (MethodReference)mCastRay.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.DeclaringType.Name == "Vector3Int" && mr.Name == "get_x").Operand;
                MethodReference refVec3IntGetY = (MethodReference)mCastRay.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.DeclaringType.Name == "Vector3Int" && mr.Name == "get_y").Operand;

                Instruction yMaxLd = mCastRay.Body.Instructions
                    .First(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference fr && fr.Name == "yMax");
                Instruction anchor = yMaxLd.Next.Next; // Prima istruzione dopo bge IL_04fc

                VariableDefinition vCell = mCastRay.Body.Variables[1];
                ILProcessor ilCast = mCastRay.Body.GetILProcessor();
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Ldarg_0));
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Ldloca_S, vCell));
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Call, refVec3IntGetX));
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Ldloca_S, vCell));
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Call, refVec3IntGetY));
                ilCast.InsertBefore(anchor, ilCast.Create(OpCodes.Call, mBrush));
            }

            // ── E. INSTALLA / AGGIORNA HOOK V4.2 (TROVA PIXEL MANCANTE - AUTO FOCUS CAMERA) ─
            MethodReference transSetPos = mod.ImportReference(transType.Methods.First(m => m.Name == "set_position" && m.Parameters.Count == 1));
            MethodReference camGetOrtho = mod.ImportReference(camType.Methods.First(m => m.Name == "get_orthographicSize" && m.Parameters.Count == 0));
            MethodReference camSetOrtho = mod.ImportReference(camType.Methods.First(m => m.Name == "set_orthographicSize" && m.Parameters.Count == 1));
            FieldReference vec3Z = mod.ImportReference(vec3Type.Fields.First(f => f.Name == "z"));

            mFocus.Body.Instructions.Clear();
            mFocus.Body.Variables.Clear();
            mFocus.Body.ExceptionHandlers.Clear();
            mFocus.Body.InitLocals = true;

            var fTarget = new VariableDefinition(mod.TypeSystem.Int32); // 0
            var fTotal  = new VariableDefinition(mod.TypeSystem.Int32); // 1
            var fJ      = new VariableDefinition(mod.TypeSystem.Int32); // 2
            var fI      = new VariableDefinition(mod.TypeSystem.Int32); // 3
            var fMv     = new VariableDefinition(mod.TypeSystem.Int32); // 4
            var fPick   = new VariableDefinition(mod.TypeSystem.Int32); // 5
            var fSeen   = new VariableDefinition(mod.TypeSystem.Int32); // 6
            var fCam    = new VariableDefinition(typeCam);              // 7
            var fP0     = new VariableDefinition(typeVec3);             // 8
            var fP1     = new VariableDefinition(typeVec3);             // 9
            var fCamPos = new VariableDefinition(typeVec3);             // 10
            mFocus.Body.Variables.Add(fTarget);
            mFocus.Body.Variables.Add(fTotal);
            mFocus.Body.Variables.Add(fJ);
            mFocus.Body.Variables.Add(fI);
            mFocus.Body.Variables.Add(fMv);
            mFocus.Body.Variables.Add(fPick);
            mFocus.Body.Variables.Add(fSeen);
            mFocus.Body.Variables.Add(fCam);
            mFocus.Body.Variables.Add(fP0);
            mFocus.Body.Variables.Add(fP1);
            mFocus.Body.Variables.Add(fCamPos);

            ILProcessor ilF = mFocus.Body.GetILProcessor();

            Instruction fPass1Start = ilF.Create(OpCodes.Ldc_I4_0);
            Instruction f1JBody     = ilF.Create(OpCodes.Ldc_I4_0);
            Instruction f1IBody     = ilF.Create(OpCodes.Ldarg_0);
            Instruction f1MatchOk   = ilF.Create(OpCodes.Ldloc_1);
            Instruction f1IInc      = ilF.Create(OpCodes.Ldloc_3);
            Instruction f1ICheck    = ilF.Create(OpCodes.Ldloc_3);
            Instruction f1JCheck    = ilF.Create(OpCodes.Ldloc_2);
            Instruction fHasTotal   = ilF.Create(OpCodes.Ldsfld, fldFocusIdx);
            Instruction f2JBody     = ilF.Create(OpCodes.Ldc_I4_0);
            Instruction f2IBody     = ilF.Create(OpCodes.Ldarg_0);
            Instruction f2MatchOk   = ilF.Create(OpCodes.Ldloc_S, fSeen);
            Instruction f2IInc      = ilF.Create(OpCodes.Ldloc_3);
            Instruction f2ICheck    = ilF.Create(OpCodes.Ldloc_3);
            Instruction f2JCheck    = ilF.Create(OpCodes.Ldloc_2);
            Instruction fFocusCell  = ilF.Create(OpCodes.Ldarg_0);
            Instruction fSkipZoom   = ilF.Create(OpCodes.Ldarg_0);
            Instruction fRet        = ilF.Create(OpCodes.Ret);

            // Guardie
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fGameOver);        ilF.Emit(OpCodes.Brtrue, fRet);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fInitialised);     ilF.Emit(OpCodes.Brfalse, fRet);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fTilemap);         ilF.Emit(OpCodes.Ldnull); ilF.Emit(OpCodes.Call, objOpEq); ilF.Emit(OpCodes.Brtrue, fRet);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fMainGridValues);  ilF.Emit(OpCodes.Brfalse, fRet);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fSavedGridValues); ilF.Emit(OpCodes.Brfalse, fRet);

            ilF.Emit(OpCodes.Call, camGetMain);
            ilF.Emit(OpCodes.Stloc_S, fCam);
            ilF.Emit(OpCodes.Ldloc_S, fCam);
            ilF.Emit(OpCodes.Ldnull);
            ilF.Emit(OpCodes.Call, objOpEq);
            ilF.Emit(OpCodes.Brtrue, fRet);

            // fTarget = this.selectedColourID
            ilF.Emit(OpCodes.Ldarg_0);
            ilF.Emit(OpCodes.Ldfld, fSelectedColourID);
            ilF.Emit(OpCodes.Stloc_0);

            // Pass 1: conta celle mancanti
            ilF.Append(fPass1Start);
            ilF.Emit(OpCodes.Stloc_1); // fTotal = 0

            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fYMax); ilF.Emit(OpCodes.Ldc_I4_1); ilF.Emit(OpCodes.Sub);
            ilF.Emit(OpCodes.Stloc_2); // fJ = yMax - 1
            ilF.Emit(OpCodes.Br, f1JCheck);

            ilF.Append(f1JBody);
            ilF.Emit(OpCodes.Stloc_3); // fI = 0
            ilF.Emit(OpCodes.Br, f1ICheck);

            ilF.Append(f1IBody);
            ilF.Emit(OpCodes.Ldfld, fMainGridValues);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Call, refInt2DGet);
            ilF.Emit(OpCodes.Stloc_S, fMv);

            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Ble, f1IInc);

            ilF.Emit(OpCodes.Ldarg_0);
            ilF.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Call, refInt2DGet);
            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Beq, f1IInc);

            ilF.Emit(OpCodes.Ldloc_0);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Ble, f1MatchOk);
            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Ldloc_0);
            ilF.Emit(OpCodes.Bne_Un, f1IInc);

            ilF.Append(f1MatchOk);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Stloc_1);

            ilF.Append(f1IInc);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Stloc_3);

            ilF.Append(f1ICheck);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fXMax);
            ilF.Emit(OpCodes.Blt, f1IBody);

            ilF.Emit(OpCodes.Ldloc_2); ilF.Emit(OpCodes.Ldc_I4_1); ilF.Emit(OpCodes.Sub);
            ilF.Emit(OpCodes.Stloc_2);

            ilF.Append(f1JCheck);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Bge, f1JBody);

            // Se fTotal == 0 e fTarget > 0, riprova cercando qualsiasi colore (fTarget = 0)
            ilF.Emit(OpCodes.Ldloc_1);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Bgt, fHasTotal);

            ilF.Emit(OpCodes.Ldloc_0);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Ble, fRet);

            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Stloc_0);
            ilF.Emit(OpCodes.Br, fPass1Start);

            // Calcola fPick = PB_FocusIdx % fTotal; PB_FocusIdx = (PB_FocusIdx + 1) & 0x7FFFFFFF;
            ilF.Append(fHasTotal);
            ilF.Emit(OpCodes.Ldloc_1);
            ilF.Emit(OpCodes.Rem);
            ilF.Emit(OpCodes.Stloc_S, fPick);

            ilF.Emit(OpCodes.Ldsfld, fldFocusIdx);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Ldc_I4, 0x7FFFFFFF);
            ilF.Emit(OpCodes.And);
            ilF.Emit(OpCodes.Stsfld, fldFocusIdx);

            // Pass 2: trova il pixel fPick-esimo
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Stloc_S, fSeen);

            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fYMax); ilF.Emit(OpCodes.Ldc_I4_1); ilF.Emit(OpCodes.Sub);
            ilF.Emit(OpCodes.Stloc_2);
            ilF.Emit(OpCodes.Br, f2JCheck);

            ilF.Append(f2JBody);
            ilF.Emit(OpCodes.Stloc_3);
            ilF.Emit(OpCodes.Br, f2ICheck);

            ilF.Append(f2IBody);
            ilF.Emit(OpCodes.Ldfld, fMainGridValues);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Call, refInt2DGet);
            ilF.Emit(OpCodes.Stloc_S, fMv);

            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Ble, f2IInc);

            ilF.Emit(OpCodes.Ldarg_0);
            ilF.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Call, refInt2DGet);
            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Beq, f2IInc);

            ilF.Emit(OpCodes.Ldloc_0);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Ble, f2MatchOk);
            ilF.Emit(OpCodes.Ldloc_S, fMv);
            ilF.Emit(OpCodes.Ldloc_0);
            ilF.Emit(OpCodes.Bne_Un, f2IInc);

            ilF.Append(f2MatchOk);
            ilF.Emit(OpCodes.Ldloc_S, fPick);
            ilF.Emit(OpCodes.Beq, fFocusCell);

            ilF.Emit(OpCodes.Ldloc_S, fSeen);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Stloc_S, fSeen);

            ilF.Append(f2IInc);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Stloc_3);

            ilF.Append(f2ICheck);
            ilF.Emit(OpCodes.Ldarg_0); ilF.Emit(OpCodes.Ldfld, fXMax);
            ilF.Emit(OpCodes.Blt, f2IBody);

            ilF.Emit(OpCodes.Ldloc_2); ilF.Emit(OpCodes.Ldc_I4_1); ilF.Emit(OpCodes.Sub);
            ilF.Emit(OpCodes.Stloc_2);

            ilF.Append(f2JCheck);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Bge, f2JBody);
            ilF.Emit(OpCodes.Br, fRet);

            // Centra Camera.main sul centro esatto della cella (fI, fJ)
            ilF.Append(fFocusCell);
            ilF.Emit(OpCodes.Ldfld, fTilemap);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Newobj, vec3IntCtor3);
            ilF.Emit(OpCodes.Callvirt, glCellToWorld);
            ilF.Emit(OpCodes.Stloc_S, fP0);

            ilF.Emit(OpCodes.Ldarg_0);
            ilF.Emit(OpCodes.Ldfld, fTilemap);
            ilF.Emit(OpCodes.Ldloc_3);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Ldloc_2);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Ldc_I4_0);
            ilF.Emit(OpCodes.Newobj, vec3IntCtor3);
            ilF.Emit(OpCodes.Callvirt, glCellToWorld);
            ilF.Emit(OpCodes.Stloc_S, fP1);

            ilF.Emit(OpCodes.Ldloc_S, fCam);
            ilF.Emit(OpCodes.Callvirt, compGetTransform);
            ilF.Emit(OpCodes.Callvirt, transGetPos);
            ilF.Emit(OpCodes.Stloc_S, fCamPos);

            ilF.Emit(OpCodes.Ldloc_S, fCam);
            ilF.Emit(OpCodes.Callvirt, compGetTransform);
            ilF.Emit(OpCodes.Ldloc_S, fP0); ilF.Emit(OpCodes.Ldfld, vec3X);
            ilF.Emit(OpCodes.Ldloc_S, fP1); ilF.Emit(OpCodes.Ldfld, vec3X);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Ldc_R4, 0.5f);
            ilF.Emit(OpCodes.Mul);
            ilF.Emit(OpCodes.Ldloc_S, fP0); ilF.Emit(OpCodes.Ldfld, vec3Y);
            ilF.Emit(OpCodes.Ldloc_S, fP1); ilF.Emit(OpCodes.Ldfld, vec3Y);
            ilF.Emit(OpCodes.Add);
            ilF.Emit(OpCodes.Ldc_R4, 0.5f);
            ilF.Emit(OpCodes.Mul);
            ilF.Emit(OpCodes.Ldloc_S, fCamPos); ilF.Emit(OpCodes.Ldfld, vec3Z);
            ilF.Emit(OpCodes.Newobj, vec3Ctor3);
            ilF.Emit(OpCodes.Callvirt, transSetPos);

            // Se la camera è troppo lontana (orthographicSize > 6f), porta a 5f per vedere chiaramente il numero
            ilF.Emit(OpCodes.Ldloc_S, fCam);
            ilF.Emit(OpCodes.Callvirt, camGetOrtho);
            ilF.Emit(OpCodes.Ldc_R4, 6f);
            ilF.Emit(OpCodes.Ble, fSkipZoom);

            ilF.Emit(OpCodes.Ldloc_S, fCam);
            ilF.Emit(OpCodes.Ldc_R4, 5f);
            ilF.Emit(OpCodes.Callvirt, camSetOrtho);

            ilF.Append(fSkipZoom);
            ilF.Emit(OpCodes.Ldc_I4_1);
            ilF.Emit(OpCodes.Call, mState);

            ilF.Append(fRet);

            // ── F. INSTALLA / AGGIORNA HOOK V4.6 (EVIDENZIATORE ADATTIVO IN TEMPO REALE) ───
            TypeDefinition colorTypeDef = unityCore.MainModule.GetType("UnityEngine.Color");
            TypeReference typeColorRef = mod.ImportReference(colorTypeDef);
            MethodReference colorCtor3Ref = mod.ImportReference(colorTypeDef.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 3));
            FieldReference colR = mod.ImportReference(colorTypeDef.Fields.First(f => f.Name == "r"));
            FieldReference colG = mod.ImportReference(colorTypeDef.Fields.First(f => f.Name == "g"));
            FieldReference colB = mod.ImportReference(colorTypeDef.Fields.First(f => f.Name == "b"));

            FieldReference refCrossColours = (FieldReference)mUpdateGrayscale.Body.Instructions
                .First(i => i.Operand is FieldReference fr && fr.Name == "colours").Operand;
            FieldReference refCrossGrayscale = (FieldReference)mUpdateGrayscale.Body.Instructions
                .First(i => i.Operand is FieldReference fr && fr.Name == "grayscale").Operand;
            MethodReference refColsGetItem = (MethodReference)mUpdateGrayscale.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "get_Item").Operand;
            MethodReference refColsGetCount = (MethodReference)clickTest.Methods
                .First(m => m.Name == "CycleDirection").Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "get_Count" && mr.DeclaringType.FullName.Contains("Color")).Operand;
            MethodReference refTileSetFlags = (MethodReference)mUpdateGrayscale.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "SetTileFlags").Operand;
            MethodReference refTileSetColor = (MethodReference)mUpdateGrayscale.Body.Instructions
                .First(i => i.Operand is MethodReference mr && mr.Name == "SetColor").Operand;

            // Helper: public static float PB_ColorDistSq(float r1, float g1, float b1, float r2, float g2, float b2)
            MethodDefinition? existingDistSq = clickTest.Methods.FirstOrDefault(m => m.Name == MethodColorDistSq);
            MethodDefinition mDistSq = existingDistSq ?? new MethodDefinition(MethodColorDistSq, MethodAttributes.Public | MethodAttributes.Static, mod.TypeSystem.Single);
            if (existingDistSq == null)
                clickTest.Methods.Add(mDistSq);
            mDistSq.Parameters.Clear();
            mDistSq.Parameters.Add(new ParameterDefinition("r1", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Parameters.Add(new ParameterDefinition("g1", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Parameters.Add(new ParameterDefinition("b1", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Parameters.Add(new ParameterDefinition("r2", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Parameters.Add(new ParameterDefinition("g2", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Parameters.Add(new ParameterDefinition("b2", ParameterAttributes.None, mod.TypeSystem.Single));
            mDistSq.Body.Instructions.Clear();
            mDistSq.Body.Variables.Clear();
            mDistSq.Body.ExceptionHandlers.Clear();
            mDistSq.Body.InitLocals = true;
            var dDr = new VariableDefinition(mod.TypeSystem.Single);
            var dDg = new VariableDefinition(mod.TypeSystem.Single);
            var dDb = new VariableDefinition(mod.TypeSystem.Single);
            mDistSq.Body.Variables.Add(dDr);
            mDistSq.Body.Variables.Add(dDg);
            mDistSq.Body.Variables.Add(dDb);
            ILProcessor ilD = mDistSq.Body.GetILProcessor();
            // dr = r1 - r2; dg = g1 - g2; db = b1 - b2; return 2*dr*dr + 4*dg*dg + 3*db*db;
            ilD.Emit(OpCodes.Ldarg_0); ilD.Emit(OpCodes.Ldarg_3); ilD.Emit(OpCodes.Sub); ilD.Emit(OpCodes.Stloc_0);
            ilD.Emit(OpCodes.Ldarg_1); ilD.Emit(OpCodes.Ldarg_S, mDistSq.Parameters[4]); ilD.Emit(OpCodes.Sub); ilD.Emit(OpCodes.Stloc_1);
            ilD.Emit(OpCodes.Ldarg_2); ilD.Emit(OpCodes.Ldarg_S, mDistSq.Parameters[5]); ilD.Emit(OpCodes.Sub); ilD.Emit(OpCodes.Stloc_2);
            ilD.Emit(OpCodes.Ldc_R4, 2.0f); ilD.Emit(OpCodes.Ldloc_0); ilD.Emit(OpCodes.Mul); ilD.Emit(OpCodes.Ldloc_0); ilD.Emit(OpCodes.Mul);
            ilD.Emit(OpCodes.Ldc_R4, 4.0f); ilD.Emit(OpCodes.Ldloc_1); ilD.Emit(OpCodes.Mul); ilD.Emit(OpCodes.Ldloc_1); ilD.Emit(OpCodes.Mul); ilD.Emit(OpCodes.Add);
            ilD.Emit(OpCodes.Ldc_R4, 3.0f); ilD.Emit(OpCodes.Ldloc_2); ilD.Emit(OpCodes.Mul); ilD.Emit(OpCodes.Ldloc_2); ilD.Emit(OpCodes.Mul); ilD.Emit(OpCodes.Add);
            ilD.Emit(OpCodes.Ret);

            // Helper: public static float PB_ColorSat(float r, float g, float b) => max(r,g,b) - min(r,g,b)
            MethodDefinition? existingSat = clickTest.Methods.FirstOrDefault(m => m.Name == MethodColorSat);
            MethodDefinition mColorSat = existingSat ?? new MethodDefinition(MethodColorSat, MethodAttributes.Public | MethodAttributes.Static, mod.TypeSystem.Single);
            if (existingSat == null)
                clickTest.Methods.Add(mColorSat);
            mColorSat.Parameters.Clear();
            mColorSat.Parameters.Add(new ParameterDefinition("r", ParameterAttributes.None, mod.TypeSystem.Single));
            mColorSat.Parameters.Add(new ParameterDefinition("g", ParameterAttributes.None, mod.TypeSystem.Single));
            mColorSat.Parameters.Add(new ParameterDefinition("b", ParameterAttributes.None, mod.TypeSystem.Single));
            mColorSat.Body.Instructions.Clear();
            mColorSat.Body.Variables.Clear();
            mColorSat.Body.ExceptionHandlers.Clear();
            mColorSat.Body.InitLocals = true;
            var sMax = new VariableDefinition(mod.TypeSystem.Single);
            var sMin = new VariableDefinition(mod.TypeSystem.Single);
            mColorSat.Body.Variables.Add(sMax);
            mColorSat.Body.Variables.Add(sMin);
            ILProcessor ilSat = mColorSat.Body.GetILProcessor();
            Instruction satNoGMax = ilSat.Create(OpCodes.Ldarg_2);
            Instruction satNoBMax = ilSat.Create(OpCodes.Ldarg_0);
            Instruction satNoGMin = ilSat.Create(OpCodes.Ldarg_2);
            Instruction satNoBMin = ilSat.Create(OpCodes.Ldloc_0);
            ilSat.Emit(OpCodes.Ldarg_0); ilSat.Emit(OpCodes.Stloc_0);
            ilSat.Emit(OpCodes.Ldarg_1); ilSat.Emit(OpCodes.Ldloc_0); ilSat.Emit(OpCodes.Ble_Un, satNoGMax);
            ilSat.Emit(OpCodes.Ldarg_1); ilSat.Emit(OpCodes.Stloc_0);
            ilSat.Append(satNoGMax); ilSat.Emit(OpCodes.Ldloc_0); ilSat.Emit(OpCodes.Ble_Un, satNoBMax);
            ilSat.Emit(OpCodes.Ldarg_2); ilSat.Emit(OpCodes.Stloc_0);
            ilSat.Append(satNoBMax); ilSat.Emit(OpCodes.Stloc_1);
            ilSat.Emit(OpCodes.Ldarg_1); ilSat.Emit(OpCodes.Ldloc_1); ilSat.Emit(OpCodes.Bge_Un, satNoGMin);
            ilSat.Emit(OpCodes.Ldarg_1); ilSat.Emit(OpCodes.Stloc_1);
            ilSat.Append(satNoGMin); ilSat.Emit(OpCodes.Ldloc_1); ilSat.Emit(OpCodes.Bge_Un, satNoBMin);
            ilSat.Emit(OpCodes.Ldarg_2); ilSat.Emit(OpCodes.Stloc_1);
            ilSat.Append(satNoBMin); ilSat.Emit(OpCodes.Ldloc_1); ilSat.Emit(OpCodes.Sub); ilSat.Emit(OpCodes.Ret);

            // public Color PB_GetHighlightColor(int x, int y)
            MethodDefinition? existingHighCol = clickTest.Methods.FirstOrDefault(m => m.Name == MethodGetHighColor);
            MethodDefinition mHighCol = existingHighCol ?? new MethodDefinition(MethodGetHighColor, MethodAttributes.Public, typeColorRef);
            if (existingHighCol == null)
                clickTest.Methods.Add(mHighCol);

            mHighCol.Parameters.Clear();
            mHighCol.Parameters.Add(new ParameterDefinition("x", ParameterAttributes.None, mod.TypeSystem.Int32));
            mHighCol.Parameters.Add(new ParameterDefinition("y", ParameterAttributes.None, mod.TypeSystem.Int32));
            mHighCol.Body.Instructions.Clear();
            mHighCol.Body.Variables.Clear();
            mHighCol.Body.ExceptionHandlers.Clear();
            mHighCol.Body.InitLocals = true;

            var hcStyle     = new VariableDefinition(mod.TypeSystem.Int32);  // 0
            var hcCol       = new VariableDefinition(typeColorRef);          // 1
            var hcM0        = new VariableDefinition(mod.TypeSystem.Single); // 2 Cyan
            var hcM1        = new VariableDefinition(mod.TypeSystem.Single); // 3 Magenta
            var hcM2        = new VariableDefinition(mod.TypeSystem.Single); // 4 Lime
            var hcM3        = new VariableDefinition(mod.TypeSystem.Single); // 5 Coral
            var hcM4        = new VariableDefinition(mod.TypeSystem.Single); // 6 Yellow
            var hcM5        = new VariableDefinition(mod.TypeSystem.Single); // 7 Blue
            var hcDy        = new VariableDefinition(mod.TypeSystem.Int32);  // 8
            var hcDx        = new VariableDefinition(mod.TypeSystem.Int32);  // 9
            var hcNy        = new VariableDefinition(mod.TypeSystem.Int32);  // 10
            var hcNx        = new VariableDefinition(mod.TypeSystem.Int32);  // 11
            var hcSv        = new VariableDefinition(mod.TypeSystem.Int32);  // 12
            var hcMv        = new VariableDefinition(mod.TypeSystem.Int32);  // 13
            var hcColsCnt   = new VariableDefinition(mod.TypeSystem.Int32);  // 14
            var hcSamples   = new VariableDefinition(mod.TypeSystem.Int32);  // 15
            var hcIsGray    = new VariableDefinition(mod.TypeSystem.Boolean);// 16
            var hcNr        = new VariableDefinition(mod.TypeSystem.Single); // 17
            var hcNg        = new VariableDefinition(mod.TypeSystem.Single); // 18
            var hcNb        = new VariableDefinition(mod.TypeSystem.Single); // 19
            var hcW         = new VariableDefinition(mod.TypeSystem.Single); // 20
            var hcDist      = new VariableDefinition(mod.TypeSystem.Single); // 21
            var hcBestVal   = new VariableDefinition(mod.TypeSystem.Single); // 22
            var hcBestIdx   = new VariableDefinition(mod.TypeSystem.Int32);  // 23
            var hcGrayLum   = new VariableDefinition(mod.TypeSystem.Single); // 24
            var hcBaseMin   = new VariableDefinition(mod.TypeSystem.Single); // 25
            var hcPainted   = new VariableDefinition(mod.TypeSystem.Int32);  // 26
            foreach (var v in new[] { hcStyle, hcCol, hcM0, hcM1, hcM2, hcM3, hcM4, hcM5, hcDy, hcDx, hcNy, hcNx, hcSv, hcMv, hcColsCnt, hcSamples, hcIsGray, hcNr, hcNg, hcNb, hcW, hcDist, hcBestVal, hcBestIdx, hcGrayLum, hcBaseMin, hcPainted })
                mHighCol.Body.Variables.Add(v);

            ILProcessor ilH = mHighCol.Body.GetILProcessor();
            Instruction hcNot1 = ilH.Create(OpCodes.Ldloc_0);
            Instruction hcNot2 = ilH.Create(OpCodes.Ldloc_0);
            Instruction hcNot3 = ilH.Create(OpCodes.Ldloc_0);
            Instruction hcNot4 = ilH.Create(OpCodes.Ldloc_0);
            Instruction hcGrey = ilH.Create(OpCodes.Ldc_R4, 0.5f);

            ilH.Emit(OpCodes.Ldsfld, fldHighStyle);
            ilH.Emit(OpCodes.Stloc_0);

            // Style 1: Ciano Elettrico (0.12, 0.90, 0.98)
            ilH.Emit(OpCodes.Ldloc_0);
            ilH.Emit(OpCodes.Ldc_I4_1);
            ilH.Emit(OpCodes.Bne_Un, hcNot1);
            ilH.Emit(OpCodes.Ldc_R4, 0.12f);
            ilH.Emit(OpCodes.Ldc_R4, 0.90f);
            ilH.Emit(OpCodes.Ldc_R4, 0.98f);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // Style 2: Magenta Neon (1.00, 0.18, 0.96)
            ilH.Append(hcNot1);
            ilH.Emit(OpCodes.Ldc_I4_2);
            ilH.Emit(OpCodes.Bne_Un, hcNot2);
            ilH.Emit(OpCodes.Ldc_R4, 1.00f);
            ilH.Emit(OpCodes.Ldc_R4, 0.18f);
            ilH.Emit(OpCodes.Ldc_R4, 0.96f);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // Style 3: Lime Acido (0.61, 1.00, 0.10)
            ilH.Append(hcNot2);
            ilH.Emit(OpCodes.Ldc_I4_3);
            ilH.Emit(OpCodes.Bne_Un, hcNot3);
            ilH.Emit(OpCodes.Ldc_R4, 0.61f);
            ilH.Emit(OpCodes.Ldc_R4, 1.00f);
            ilH.Emit(OpCodes.Ldc_R4, 0.10f);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // Style 4: Viola UV (0.65, 0.30, 1.00)
            ilH.Append(hcNot3);
            ilH.Emit(OpCodes.Ldc_I4_4);
            ilH.Emit(OpCodes.Bne_Un, hcNot4);
            ilH.Emit(OpCodes.Ldc_R4, 0.65f);
            ilH.Emit(OpCodes.Ldc_R4, 0.30f);
            ilH.Emit(OpCodes.Ldc_R4, 1.00f);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // Style 5: Adattivo in tempo reale — Base grigio (0.5,0.5,0.5), cambia colore SOLO se
            // ci sono vicini già colorati che rendono il grigio poco visibile (distanza percettiva < 0.85)
            ilH.Append(hcNot4);
            ilH.Emit(OpCodes.Ldc_I4_5);
            ilH.Emit(OpCodes.Bne_Un, hcGrey);

            // Guardie: se griglie non pronte, resta grigio neutro
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fCrossLevel);      ilH.Emit(OpCodes.Brfalse, hcGrey);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fMainGridValues);  ilH.Emit(OpCodes.Brfalse, hcGrey);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fSavedGridValues); ilH.Emit(OpCodes.Brfalse, hcGrey);

            // colsCount = crossLevel.colours != null ? crossLevel.colours.Count : 0; isGray = crossLevel.grayscale;
            Instruction adHaveCols = ilH.Create(OpCodes.Nop);
            ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Stloc_S, hcColsCnt);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fCrossLevel); ilH.Emit(OpCodes.Ldfld, refCrossColours); ilH.Emit(OpCodes.Brfalse, adHaveCols);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fCrossLevel); ilH.Emit(OpCodes.Ldfld, refCrossColours); ilH.Emit(OpCodes.Callvirt, refColsGetCount); ilH.Emit(OpCodes.Stloc_S, hcColsCnt);
            ilH.Append(adHaveCols);

            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fCrossLevel); ilH.Emit(OpCodes.Ldfld, refCrossGrayscale); ilH.Emit(OpCodes.Stloc_S, hcIsGray);

            // Inizializza m0..m5 = 99f, baseMin = 99f, samples = 0, painted = 0
            foreach (var mv in new[] { hcM0, hcM1, hcM2, hcM3, hcM4, hcM5, hcBaseMin })
            {
                ilH.Emit(OpCodes.Ldc_R4, 99.0f);
                ilH.Emit(OpCodes.Stloc_S, mv);
            }
            ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Stloc_S, hcSamples);
            ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Stloc_S, hcPainted);

            // Helper locale: aggiorna tutti e 6 i candidati rispetto a (hcNr, hcNg, hcNb) con peso hcW
            (float r, float g, float b, VariableDefinition mVar)[] adaptCands =
            {
                (0.00f, 0.92f, 1.00f, hcM0), // 0: Ciano Elettrico
                (1.00f, 0.08f, 0.88f, hcM1), // 1: Magenta Neon
                (0.48f, 1.00f, 0.05f, hcM2), // 2: Lime Acido
                (1.00f, 0.16f, 0.18f, hcM3), // 3: Rosso Corallo
                (1.00f, 0.92f, 0.00f, hcM4), // 4: Giallo Solare
                (0.20f, 0.42f, 1.00f, hcM5)  // 5: Blu Elettrico
            };

            void EmitUpdateAllCandidates()
            {
                foreach (var c in adaptCands)
                {
                    Instruction skipMin = ilH.Create(OpCodes.Nop);
                    ilH.Emit(OpCodes.Ldc_R4, c.r);
                    ilH.Emit(OpCodes.Ldc_R4, c.g);
                    ilH.Emit(OpCodes.Ldc_R4, c.b);
                    ilH.Emit(OpCodes.Ldloc_S, hcNr);
                    ilH.Emit(OpCodes.Ldloc_S, hcNg);
                    ilH.Emit(OpCodes.Ldloc_S, hcNb);
                    ilH.Emit(OpCodes.Call, mDistSq);
                    ilH.Emit(OpCodes.Ldloc_S, hcW);
                    ilH.Emit(OpCodes.Mul);
                    ilH.Emit(OpCodes.Stloc_S, hcDist);
                    ilH.Emit(OpCodes.Ldloc_S, hcDist);
                    ilH.Emit(OpCodes.Ldloc_S, c.mVar);
                    ilH.Emit(OpCodes.Bge_Un, skipMin);
                    ilH.Emit(OpCodes.Ldloc_S, hcDist);
                    ilH.Emit(OpCodes.Stloc_S, c.mVar);
                    ilH.Append(skipMin);
                }
            }

            // for (dy = -2; dy <= 2; dy++)
            Instruction adDyCheck = ilH.Create(OpCodes.Ldloc_S, hcDy);
            Instruction adDyBody  = ilH.Create(OpCodes.Ldarg_2);
            Instruction adDyInc   = ilH.Create(OpCodes.Ldloc_S, hcDy);
            Instruction adDxCheck = ilH.Create(OpCodes.Ldloc_S, hcDx);
            Instruction adDxBody  = ilH.Create(OpCodes.Ldloc_S, hcDx);
            Instruction adDxInc   = ilH.Create(OpCodes.Ldloc_S, hcDx);
            Instruction adCheckUncol = ilH.Create(OpCodes.Ldloc_S, hcSv);
            Instruction adDoScore    = ilH.Create(OpCodes.Ldloc_S, hcSamples);

            ilH.Emit(OpCodes.Ldc_I4, -2); ilH.Emit(OpCodes.Stloc_S, hcDy);
            ilH.Emit(OpCodes.Br, adDyCheck);

            ilH.Append(adDyBody);
            ilH.Emit(OpCodes.Ldloc_S, hcDy); ilH.Emit(OpCodes.Add); ilH.Emit(OpCodes.Stloc_S, hcNy);
            ilH.Emit(OpCodes.Ldloc_S, hcNy); ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Blt, adDyInc);
            ilH.Emit(OpCodes.Ldloc_S, hcNy); ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fYMax); ilH.Emit(OpCodes.Bge, adDyInc);

            ilH.Emit(OpCodes.Ldc_I4, -2); ilH.Emit(OpCodes.Stloc_S, hcDx);
            ilH.Emit(OpCodes.Br, adDxCheck);

            // Body dx
            ilH.Append(adDxBody);
            Instruction adNotCenter = ilH.Create(OpCodes.Ldarg_1);
            ilH.Emit(OpCodes.Brtrue, adNotCenter);
            ilH.Emit(OpCodes.Ldloc_S, hcDy);
            ilH.Emit(OpCodes.Brfalse, adDxInc);

            ilH.Append(adNotCenter);
            ilH.Emit(OpCodes.Ldloc_S, hcDx); ilH.Emit(OpCodes.Add); ilH.Emit(OpCodes.Stloc_S, hcNx);
            ilH.Emit(OpCodes.Ldloc_S, hcNx); ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Blt, adDxInc);
            ilH.Emit(OpCodes.Ldloc_S, hcNx); ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fXMax); ilH.Emit(OpCodes.Bge, adDxInc);

            // sv = savedGridValues.Get(nx, ny);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilH.Emit(OpCodes.Ldloc_S, hcNx); ilH.Emit(OpCodes.Ldloc_S, hcNy);
            ilH.Emit(OpCodes.Call, refInt2DGet);
            ilH.Emit(OpCodes.Stloc_S, hcSv);

            // if (sv > 0 && sv <= colsCount)
            ilH.Emit(OpCodes.Ldloc_S, hcSv); ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Ble, adCheckUncol);
            ilH.Emit(OpCodes.Ldloc_S, hcSv); ilH.Emit(OpCodes.Ldloc_S, hcColsCnt); ilH.Emit(OpCodes.Bgt, adCheckUncol);

            // hcCol = crossLevel.colours[sv - 1];
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fCrossLevel); ilH.Emit(OpCodes.Ldfld, refCrossColours);
            ilH.Emit(OpCodes.Ldloc_S, hcSv); ilH.Emit(OpCodes.Ldc_I4_1); ilH.Emit(OpCodes.Sub);
            ilH.Emit(OpCodes.Callvirt, refColsGetItem);
            ilH.Emit(OpCodes.Stloc_1);

            // if (isGray && sv != selectedColourID) -> gray lum * 0.75f (albedo reale sprite tileDone = 192/255 = 0.75!)
            Instruction adUseRealRgb = ilH.Create(OpCodes.Ldloc_1);
            Instruction adSetColW    = ilH.Create(OpCodes.Ldc_R4, 1.35f);
            ilH.Emit(OpCodes.Ldloc_S, hcIsGray); ilH.Emit(OpCodes.Brfalse, adUseRealRgb);
            ilH.Emit(OpCodes.Ldloc_S, hcSv); ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fSelectedColourID); ilH.Emit(OpCodes.Beq, adUseRealRgb);

            ilH.Emit(OpCodes.Ldloc_1); ilH.Emit(OpCodes.Ldfld, colR); ilH.Emit(OpCodes.Ldc_R4, 0.299f); ilH.Emit(OpCodes.Mul);
            ilH.Emit(OpCodes.Ldloc_1); ilH.Emit(OpCodes.Ldfld, colG); ilH.Emit(OpCodes.Ldc_R4, 0.587f); ilH.Emit(OpCodes.Mul); ilH.Emit(OpCodes.Add);
            ilH.Emit(OpCodes.Ldloc_1); ilH.Emit(OpCodes.Ldfld, colB); ilH.Emit(OpCodes.Ldc_R4, 0.114f); ilH.Emit(OpCodes.Mul); ilH.Emit(OpCodes.Add);
            ilH.Emit(OpCodes.Ldc_R4, 0.75f); ilH.Emit(OpCodes.Mul);
            ilH.Emit(OpCodes.Stloc_S, hcGrayLum);
            ilH.Emit(OpCodes.Ldloc_S, hcGrayLum); ilH.Emit(OpCodes.Stloc_S, hcNr);
            ilH.Emit(OpCodes.Ldloc_S, hcGrayLum); ilH.Emit(OpCodes.Stloc_S, hcNg);
            ilH.Emit(OpCodes.Ldloc_S, hcGrayLum); ilH.Emit(OpCodes.Stloc_S, hcNb);
            ilH.Emit(OpCodes.Br, adSetColW);

            ilH.Append(adUseRealRgb);
            ilH.Emit(OpCodes.Ldfld, colR); ilH.Emit(OpCodes.Ldc_R4, 0.75f); ilH.Emit(OpCodes.Mul); ilH.Emit(OpCodes.Stloc_S, hcNr);
            ilH.Emit(OpCodes.Ldloc_1); ilH.Emit(OpCodes.Ldfld, colG); ilH.Emit(OpCodes.Ldc_R4, 0.75f); ilH.Emit(OpCodes.Mul); ilH.Emit(OpCodes.Stloc_S, hcNg);
            ilH.Emit(OpCodes.Ldloc_1); ilH.Emit(OpCodes.Ldfld, colB); ilH.Emit(OpCodes.Ldc_R4, 0.75f); ilH.Emit(OpCodes.Mul); ilH.Emit(OpCodes.Stloc_S, hcNb);

            // weight = (|dx| <= 1 && |dy| <= 1) ? 1.0f : 1.35f
            // Trigger basso contrasto SOLO se il vicino colorato è a diretto contatto (|dx|<=1 && |dy|<=1)
            // ED è poco saturo (sat < 0.22: bianco/grigio/argento/neutro) E vicino al grigio base (dist < 0.75)
            ilH.Append(adSetColW);
            ilH.Emit(OpCodes.Stloc_S, hcW);
            ilH.Emit(OpCodes.Ldloc_S, hcDx); ilH.Emit(OpCodes.Ldc_I4_M1); ilH.Emit(OpCodes.Blt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDx); ilH.Emit(OpCodes.Ldc_I4_1);  ilH.Emit(OpCodes.Bgt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDy); ilH.Emit(OpCodes.Ldc_I4_M1); ilH.Emit(OpCodes.Blt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDy); ilH.Emit(OpCodes.Ldc_I4_1);  ilH.Emit(OpCodes.Bgt, adDoScore);
            ilH.Emit(OpCodes.Ldc_R4, 1.00f); ilH.Emit(OpCodes.Stloc_S, hcW);

            // Controlla saturazione del vicino colorato a contatto: se vivido (sat >= 0.22), il grigio risalta già bene!
            ilH.Emit(OpCodes.Ldloc_S, hcNr); ilH.Emit(OpCodes.Ldloc_S, hcNg); ilH.Emit(OpCodes.Ldloc_S, hcNb);
            ilH.Emit(OpCodes.Call, mColorSat);
            ilH.Emit(OpCodes.Ldc_R4, 0.22f);
            ilH.Emit(OpCodes.Bge_Un, adDoScore);

            // Vicino neutro/grigio/bianco a contatto: calcola distanza dal grigio base (0.5, 0.5, 0.5)
            ilH.Emit(OpCodes.Ldc_R4, 0.50f); ilH.Emit(OpCodes.Ldc_R4, 0.50f); ilH.Emit(OpCodes.Ldc_R4, 0.50f);
            ilH.Emit(OpCodes.Ldloc_S, hcNr); ilH.Emit(OpCodes.Ldloc_S, hcNg); ilH.Emit(OpCodes.Ldloc_S, hcNb);
            ilH.Emit(OpCodes.Call, mDistSq);
            ilH.Emit(OpCodes.Stloc_S, hcDist);
            ilH.Emit(OpCodes.Ldloc_S, hcDist); ilH.Emit(OpCodes.Ldc_R4, 0.75f); ilH.Emit(OpCodes.Bge_Un, adDoScore);

            // Basso contrasto rilevato! Segna hcPainted = 1 (flag trigger)
            ilH.Emit(OpCodes.Ldc_I4_1); ilH.Emit(OpCodes.Stloc_S, hcPainted);
            ilH.Emit(OpCodes.Br, adDoScore);

            // Uncolored neighbor: sv == -1 && mv > 0 && mv != selectedColourID -> white (1,1,1)
            ilH.Append(adCheckUncol);
            ilH.Emit(OpCodes.Ldc_I4_M1); ilH.Emit(OpCodes.Bne_Un, adDxInc);
            ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fMainGridValues);
            ilH.Emit(OpCodes.Ldloc_S, hcNx); ilH.Emit(OpCodes.Ldloc_S, hcNy);
            ilH.Emit(OpCodes.Call, refInt2DGet);
            ilH.Emit(OpCodes.Stloc_S, hcMv);
            ilH.Emit(OpCodes.Ldloc_S, hcMv); ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Ble, adDxInc);
            ilH.Emit(OpCodes.Ldloc_S, hcMv); ilH.Emit(OpCodes.Ldarg_0); ilH.Emit(OpCodes.Ldfld, fSelectedColourID); ilH.Emit(OpCodes.Beq, adDxInc);

            ilH.Emit(OpCodes.Ldc_R4, 1.0f); ilH.Emit(OpCodes.Stloc_S, hcNr);
            ilH.Emit(OpCodes.Ldc_R4, 1.0f); ilH.Emit(OpCodes.Stloc_S, hcNg);
            ilH.Emit(OpCodes.Ldc_R4, 1.0f); ilH.Emit(OpCodes.Stloc_S, hcNb);
            ilH.Emit(OpCodes.Ldc_R4, 1.50f); ilH.Emit(OpCodes.Stloc_S, hcW);
            ilH.Emit(OpCodes.Ldloc_S, hcDx); ilH.Emit(OpCodes.Ldc_I4_M1); ilH.Emit(OpCodes.Blt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDx); ilH.Emit(OpCodes.Ldc_I4_1);  ilH.Emit(OpCodes.Bgt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDy); ilH.Emit(OpCodes.Ldc_I4_M1); ilH.Emit(OpCodes.Blt, adDoScore);
            ilH.Emit(OpCodes.Ldloc_S, hcDy); ilH.Emit(OpCodes.Ldc_I4_1);  ilH.Emit(OpCodes.Bgt, adDoScore);
            ilH.Emit(OpCodes.Ldc_R4, 1.15f); ilH.Emit(OpCodes.Stloc_S, hcW);

            // samples++ & update m0..m5
            ilH.Append(adDoScore);
            ilH.Emit(OpCodes.Ldc_I4_1); ilH.Emit(OpCodes.Add); ilH.Emit(OpCodes.Stloc_S, hcSamples);
            EmitUpdateAllCandidates();

            ilH.Append(adDxInc);
            ilH.Emit(OpCodes.Ldc_I4_1); ilH.Emit(OpCodes.Add); ilH.Emit(OpCodes.Stloc_S, hcDx);
            ilH.Append(adDxCheck);
            ilH.Emit(OpCodes.Ldc_I4_2); ilH.Emit(OpCodes.Ble, adDxBody);

            ilH.Append(adDyInc);
            ilH.Emit(OpCodes.Ldc_I4_1); ilH.Emit(OpCodes.Add); ilH.Emit(OpCodes.Stloc_S, hcDy);
            ilH.Append(adDyCheck);
            ilH.Emit(OpCodes.Ldc_I4_2); ilH.Emit(OpCodes.Ble, adDyBody);

            // Se nessun vicino colorato a contatto ha basso contrasto col grigio -> resta grigio neutro!
            ilH.Emit(OpCodes.Ldloc_S, hcPainted); ilH.Emit(OpCodes.Brfalse, hcGrey);

            // Altrimenti il grigio è poco visibile rispetto ai vicini colorati -> scegli argmax(m0..m5)
            ilH.Emit(OpCodes.Ldloc_S, hcM0);
            ilH.Emit(OpCodes.Stloc_S, hcBestVal);
            ilH.Emit(OpCodes.Ldc_I4_0); ilH.Emit(OpCodes.Stloc_S, hcBestIdx);

            for (int ci = 1; ci < adaptCands.Length; ci++)
            {
                Instruction skipBeat = ilH.Create(OpCodes.Nop);
                ilH.Emit(OpCodes.Ldloc_S, adaptCands[ci].mVar);
                ilH.Emit(OpCodes.Ldloc_S, hcBestVal);
                ilH.Emit(OpCodes.Ble_Un, skipBeat);
                ilH.Emit(OpCodes.Ldloc_S, adaptCands[ci].mVar);
                ilH.Emit(OpCodes.Stloc_S, hcBestVal);
                ilH.Emit(OpCodes.Ldc_I4, ci);
                ilH.Emit(OpCodes.Stloc_S, hcBestIdx);
                ilH.Append(skipBeat);
            }

            // Ritorna il colore vincente
            for (int ci = 0; ci < adaptCands.Length - 1; ci++)
            {
                Instruction nextC = ilH.Create(OpCodes.Nop);
                ilH.Emit(OpCodes.Ldloc_S, hcBestIdx);
                ilH.Emit(OpCodes.Ldc_I4, ci);
                ilH.Emit(OpCodes.Bne_Un, nextC);
                ilH.Emit(OpCodes.Ldc_R4, adaptCands[ci].r);
                ilH.Emit(OpCodes.Ldc_R4, adaptCands[ci].g);
                ilH.Emit(OpCodes.Ldc_R4, adaptCands[ci].b);
                ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
                ilH.Emit(OpCodes.Ret);
                ilH.Append(nextC);
            }
            var lastC = adaptCands[adaptCands.Length - 1];
            ilH.Emit(OpCodes.Ldc_R4, lastC.r);
            ilH.Emit(OpCodes.Ldc_R4, lastC.g);
            ilH.Emit(OpCodes.Ldc_R4, lastC.b);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // Style 0 (default) & Adattivo quando non serve cambiare colore: Grigio classico (0.5, 0.5, 0.5)
            ilH.Append(hcGrey);
            ilH.Emit(OpCodes.Ldc_R4, 0.5f);
            ilH.Emit(OpCodes.Ldc_R4, 0.5f);
            ilH.Emit(OpCodes.Newobj, colorCtor3Ref);
            ilH.Emit(OpCodes.Ret);

            // public void PB_RefreshAdaptiveNeighbors(int cx, int cy) — aggiorna in tempo reale i vicini evidenziati 5x5
            MethodDefinition? existingRefAdapt = clickTest.Methods.FirstOrDefault(m => m.Name == MethodRefreshAdapt);
            bool alreadyHadRefAdapt = existingRefAdapt != null;
            MethodDefinition mRefAdapt = existingRefAdapt ?? new MethodDefinition(MethodRefreshAdapt, MethodAttributes.Public, mod.TypeSystem.Void);
            if (!alreadyHadRefAdapt)
                clickTest.Methods.Add(mRefAdapt);

            mRefAdapt.Parameters.Clear();
            mRefAdapt.Parameters.Add(new ParameterDefinition("cx", ParameterAttributes.None, mod.TypeSystem.Int32));
            mRefAdapt.Parameters.Add(new ParameterDefinition("cy", ParameterAttributes.None, mod.TypeSystem.Int32));
            mRefAdapt.Body.Instructions.Clear();
            mRefAdapt.Body.Variables.Clear();
            mRefAdapt.Body.ExceptionHandlers.Clear();
            mRefAdapt.Body.InitLocals = true;

            var raDy  = new VariableDefinition(mod.TypeSystem.Int32); // 0
            var raDx  = new VariableDefinition(mod.TypeSystem.Int32); // 1
            var raNy  = new VariableDefinition(mod.TypeSystem.Int32); // 2
            var raNx  = new VariableDefinition(mod.TypeSystem.Int32); // 3
            var raPos = new VariableDefinition(typeVec3Int);          // 4
            mRefAdapt.Body.Variables.Add(raDy);
            mRefAdapt.Body.Variables.Add(raDx);
            mRefAdapt.Body.Variables.Add(raNy);
            mRefAdapt.Body.Variables.Add(raNx);
            mRefAdapt.Body.Variables.Add(raPos);

            ILProcessor ilRa = mRefAdapt.Body.GetILProcessor();
            Instruction raRet     = ilRa.Create(OpCodes.Ret);
            Instruction raDyCheck = ilRa.Create(OpCodes.Ldloc_0);
            Instruction raDyBody  = ilRa.Create(OpCodes.Ldarg_2);
            Instruction raDyInc   = ilRa.Create(OpCodes.Ldloc_0);
            Instruction raDxCheck = ilRa.Create(OpCodes.Ldloc_1);
            Instruction raDxBody  = ilRa.Create(OpCodes.Ldloc_1);
            Instruction raDxInc   = ilRa.Create(OpCodes.Ldloc_1);

            // Fast exit se non siamo in modalità Evidenziatore Adattivo (Style == 5)
            ilRa.Emit(OpCodes.Ldsfld, fldHighRef);     ilRa.Emit(OpCodes.Brfalse, raRet);
            ilRa.Emit(OpCodes.Ldsfld, fldHighStyle);   ilRa.Emit(OpCodes.Ldc_I4_5); ilRa.Emit(OpCodes.Bne_Un, raRet);
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fTilemap);         ilRa.Emit(OpCodes.Call, objOpImplicit); ilRa.Emit(OpCodes.Brfalse, raRet);
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fMainGridValues);  ilRa.Emit(OpCodes.Brfalse, raRet);
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fSavedGridValues); ilRa.Emit(OpCodes.Brfalse, raRet);

            ilRa.Emit(OpCodes.Ldc_I4, -2); ilRa.Emit(OpCodes.Stloc_0);
            ilRa.Emit(OpCodes.Br, raDyCheck);

            ilRa.Append(raDyBody);
            ilRa.Emit(OpCodes.Ldloc_0); ilRa.Emit(OpCodes.Add); ilRa.Emit(OpCodes.Stloc_2);
            ilRa.Emit(OpCodes.Ldloc_2); ilRa.Emit(OpCodes.Ldc_I4_0); ilRa.Emit(OpCodes.Blt, raDyInc);
            ilRa.Emit(OpCodes.Ldloc_2); ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fYMax); ilRa.Emit(OpCodes.Bge, raDyInc);

            ilRa.Emit(OpCodes.Ldc_I4, -2); ilRa.Emit(OpCodes.Stloc_1);
            ilRa.Emit(OpCodes.Br, raDxCheck);

            ilRa.Append(raDxBody);
            Instruction raNotSelf = ilRa.Create(OpCodes.Ldarg_1);
            ilRa.Emit(OpCodes.Brtrue, raNotSelf);
            ilRa.Emit(OpCodes.Ldloc_0); ilRa.Emit(OpCodes.Brfalse, raDxInc);

            ilRa.Append(raNotSelf);
            ilRa.Emit(OpCodes.Ldloc_1); ilRa.Emit(OpCodes.Add); ilRa.Emit(OpCodes.Stloc_3);
            ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldc_I4_0); ilRa.Emit(OpCodes.Blt, raDxInc);
            ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fXMax); ilRa.Emit(OpCodes.Bge, raDxInc);

            // Solo celle non colorate (saved == -1) del colore attivo (main == selectedColourID)
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fSavedGridValues);
            ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldloc_2);
            ilRa.Emit(OpCodes.Call, refInt2DGet);
            ilRa.Emit(OpCodes.Ldc_I4_M1); ilRa.Emit(OpCodes.Bne_Un, raDxInc);

            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fMainGridValues);
            ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldloc_2);
            ilRa.Emit(OpCodes.Call, refInt2DGet);
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fSelectedColourID);
            ilRa.Emit(OpCodes.Bne_Un, raDxInc);

            ilRa.Emit(OpCodes.Ldloca_S, raPos);
            ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldloc_2); ilRa.Emit(OpCodes.Ldc_I4_0);
            ilRa.Emit(OpCodes.Call, vec3IntCtor3);

            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fTilemap);
            ilRa.Emit(OpCodes.Ldloc_S, raPos); ilRa.Emit(OpCodes.Ldc_I4_0);
            ilRa.Emit(OpCodes.Callvirt, refTileSetFlags);

            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldfld, fTilemap);
            ilRa.Emit(OpCodes.Ldloc_S, raPos);
            ilRa.Emit(OpCodes.Ldarg_0); ilRa.Emit(OpCodes.Ldloc_3); ilRa.Emit(OpCodes.Ldloc_2);
            ilRa.Emit(OpCodes.Call, mHighCol);
            ilRa.Emit(OpCodes.Callvirt, refTileSetColor);

            ilRa.Append(raDxInc);
            ilRa.Emit(OpCodes.Ldc_I4_1); ilRa.Emit(OpCodes.Add); ilRa.Emit(OpCodes.Stloc_1);
            ilRa.Append(raDxCheck);
            ilRa.Emit(OpCodes.Ldc_I4_2); ilRa.Emit(OpCodes.Ble, raDxBody);

            ilRa.Append(raDyInc);
            ilRa.Emit(OpCodes.Ldc_I4_1); ilRa.Emit(OpCodes.Add); ilRa.Emit(OpCodes.Stloc_0);
            ilRa.Append(raDyCheck);
            ilRa.Emit(OpCodes.Ldc_I4_2); ilRa.Emit(OpCodes.Ble, raDyBody);

            ilRa.Append(raRet);

            // Aggiorna in-place UpdateGrayscale e SetSingleCell: sostituisce (0.5f, 0.5f, 0.5f, newobj Color) con this.PB_GetHighlightColor(x, y)
            ReplaceHardcodedGreyWithHighlightCall(mUpdateGrayscale, mHighCol, useLocals01: true);
            ReplaceHardcodedGreyWithHighlightCall(mSetSingleCell, mHighCol, useLocals01: false);

            // Inietta this.PB_RefreshAdaptiveNeighbors(x, y) in SetSingleCell sui percorsi di cella colorata
            if (!alreadyHadRefAdapt)
            {
                InjectAdaptiveNeighborRefreshInSetSingleCell(mSetSingleCell, mRefAdapt);
            }

            // ── G. INSTALLA / AGGIORNA HOOK V4.4 + V4.5 + V4.6 (EVENTI + EVIDENZIATORE ADATTIVO) ───
            FieldDefinition? fldHookV44 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV44);
            if (fldHookV44 == null)
            {
                fldHookV44 = new FieldDefinition(FieldHookV44, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV44);
            }
            FieldDefinition? fldHookV45 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV45);
            if (fldHookV45 == null)
            {
                fldHookV45 = new FieldDefinition(FieldHookV45, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV45);
            }
            FieldDefinition? fldHookV46 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV46);
            if (fldHookV46 == null)
            {
                fldHookV46 = new FieldDefinition(FieldHookV46, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV46);
            }
            FieldDefinition? fldHookV47 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV47);
            if (fldHookV47 == null)
            {
                fldHookV47 = new FieldDefinition(FieldHookV47, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV47);
            }
            FieldDefinition? fldHookV48 = clickTest.Fields.FirstOrDefault(f => f.Name == FieldHookV48);
            if (fldHookV48 == null)
            {
                fldHookV48 = new FieldDefinition(FieldHookV48, FieldAttributes.Public | FieldAttributes.Static, mod.TypeSystem.Boolean);
                clickTest.Fields.Add(fldHookV48);
            }

            MethodDefinition? existingReadSeas = clickTest.Methods.FirstOrDefault(m => m.Name == MethodReadSeasonal);
            bool alreadyHadSeasonal = existingReadSeas != null;
            MethodDefinition mReadSeas = existingReadSeas ?? new MethodDefinition(MethodReadSeasonal, MethodAttributes.Public | MethodAttributes.Static, mod.TypeSystem.Int32);
            if (!alreadyHadSeasonal)
                clickTest.Methods.Add(mReadSeas);

            mReadSeas.Body.Instructions.Clear();
            mReadSeas.Body.Variables.Clear();
            mReadSeas.Body.ExceptionHandlers.Clear();
            mReadSeas.Body.InitLocals = true;
            var vSeasVal = new VariableDefinition(mod.TypeSystem.Int32);
            mReadSeas.Body.Variables.Add(vSeasVal);

            string seasonalCfgFull = Path.Combine(managedDir, SeasonalCfgFileName);
            ILProcessor ilS = mReadSeas.Body.GetILProcessor();
            Instruction seasAutoRet = ilS.Create(OpCodes.Ldc_I4_M1);

            ilS.Emit(OpCodes.Ldstr, seasonalCfgFull);
            ilS.Emit(OpCodes.Call, fileExistsRef);
            ilS.Emit(OpCodes.Brfalse, seasAutoRet);

            ilS.Emit(OpCodes.Ldstr, seasonalCfgFull);
            ilS.Emit(OpCodes.Call, fileReadAllRef);
            ilS.Emit(OpCodes.Ldloca_S, vSeasVal);
            ilS.Emit(OpCodes.Call, intTryParseRef);
            ilS.Emit(OpCodes.Brfalse, seasAutoRet);

            ilS.Emit(OpCodes.Ldloc_0);
            ilS.Emit(OpCodes.Ldc_I4_0);
            ilS.Emit(OpCodes.Blt, seasAutoRet);

            ilS.Emit(OpCodes.Ldloc_0);
            ilS.Emit(OpCodes.Ldc_I4_7);
            ilS.Emit(OpCodes.Bgt, seasAutoRet);

            ilS.Emit(OpCodes.Ldloc_0);
            ilS.Emit(OpCodes.Ret);

            ilS.Append(seasAutoRet);
            ilS.Emit(OpCodes.Ret);

            if (!alreadyHadSeasonal)
            {
                PatchSeasonalStartMethod(mod.GetType("EventTriggerSystem"), mReadSeas);
                PatchSeasonalStartMethod(mod.GetType("UIWalkOn"), mReadSeas);
            }

            asm.Write(tempPath);
        }

        File.Copy(tempPath, dllPath, overwrite: true);
        File.Delete(tempPath);
        return true;
    }

    private static void ReplaceHardcodedGreyWithHighlightCall(MethodDefinition method, MethodDefinition mHighCol, bool useLocals01)
    {
        ConvertShortBranchesToFull(method.Body);
        var ins = method.Body.Instructions;
        for (int idx = 0; idx + 3 < ins.Count; idx++)
        {
            bool isGreyCtor =
                ins[idx].OpCode == OpCodes.Ldc_R4 && ins[idx].Operand is float f0 && Math.Abs(f0 - 0.5f) < 0.001f &&
                ins[idx + 1].OpCode == OpCodes.Ldc_R4 && ins[idx + 1].Operand is float f1 && Math.Abs(f1 - 0.5f) < 0.001f &&
                ins[idx + 2].OpCode == OpCodes.Ldc_R4 && ins[idx + 2].Operand is float f2 && Math.Abs(f2 - 0.5f) < 0.001f &&
                ins[idx + 3].OpCode == OpCodes.Newobj && ins[idx + 3].Operand is MethodReference mr && mr.DeclaringType.Name == "Color";

            bool isLegacyCall =
                ins[idx].OpCode == OpCodes.Ldarg_0 &&
                ins[idx + 1].OpCode == OpCodes.Call && ins[idx + 1].Operand is MethodReference mrLegacy && mrLegacy.Name == MethodGetHighColor &&
                ins[idx + 2].OpCode == OpCodes.Nop &&
                ins[idx + 3].OpCode == OpCodes.Nop;

            if (isGreyCtor || isLegacyCall)
            {
                // Mantiene ins[idx] in-place così eventuali branch che puntavano a ins[idx] restano 100% validi!
                ins[idx].OpCode = OpCodes.Ldarg_0;
                ins[idx].Operand = null;
                ins[idx + 1].OpCode = useLocals01 ? OpCodes.Ldloc_0 : OpCodes.Ldarg_1;
                ins[idx + 1].Operand = null;
                ins[idx + 2].OpCode = useLocals01 ? OpCodes.Ldloc_1 : OpCodes.Ldarg_2;
                ins[idx + 2].Operand = null;
                ins[idx + 3].OpCode = OpCodes.Call;
                ins[idx + 3].Operand = mHighCol;
            }
        }
    }

    private static void InjectAdaptiveNeighborRefreshInSetSingleCell(MethodDefinition mSetSingleCell, MethodDefinition mRefAdapt)
    {
        ConvertShortBranchesToFull(mSetSingleCell.Body);
        ILProcessor il = mSetSingleCell.Body.GetILProcessor();

        // Trova il ret finale (dopo SetTile con tileDone — cella colorata correttamente)
        Instruction lastRet = mSetSingleCell.Body.Instructions[mSetSingleCell.Body.Instructions.Count - 1];
        if (lastRet.OpCode == OpCodes.Ret)
        {
            il.InsertBefore(lastRet, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(lastRet, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(lastRet, il.Create(OpCodes.Ldarg_2));
            il.InsertBefore(lastRet, il.Create(OpCodes.Call, mRefAdapt));
        }
    }

    private static void PatchSeasonalStartMethod(TypeDefinition? targetType, MethodDefinition mReadSeas)
    {
        if (targetType == null)
            return;

        MethodDefinition? startMethod = targetType.Methods.FirstOrDefault(m => m.Name == "Start");
        FieldDefinition? fSeasEv = targetType.Fields.FirstOrDefault(f => f.Name == "seasonalEvent");
        if (startMethod == null || fSeasEv == null)
            return;

        ConvertShortBranchesToFull(startMethod.Body);

        // Trova il punto esatto subito dopo "loc.0 = CrossLevelStorageHolder.inst; loc.1 = false;" (primo ldloc.0)
        // e il punto di controllo finale "if (!loc.1) Destroy(gameObject)" (primo ldloc.1)
        Instruction? afterInit = startMethod.Body.Instructions.FirstOrDefault(i => i.OpCode == OpCodes.Ldloc_0);
        Instruction? checkFlag = startMethod.Body.Instructions.FirstOrDefault(i => i.OpCode == OpCodes.Ldloc_1);
        if (afterInit == null || checkFlag == null)
            return;

        var vOv = new VariableDefinition(startMethod.Module.TypeSystem.Int32);
        startMethod.Body.Variables.Add(vOv);

        ILProcessor il = startMethod.Body.GetILProcessor();
        // int ov = ClickTest.PB_ReadSeasonalOverride();
        // if (ov >= 0) {
        //   loc.1 = (ov != 0) && ((int)this.seasonalEvent == ov);
        //   goto checkFlag;
        // }
        Instruction[] patch =
        {
            il.Create(OpCodes.Call, mReadSeas),
            il.Create(OpCodes.Stloc_S, vOv),
            il.Create(OpCodes.Ldloc_S, vOv),
            il.Create(OpCodes.Ldc_I4_0),
            il.Create(OpCodes.Blt, afterInit),
            il.Create(OpCodes.Ldloc_S, vOv),
            il.Create(OpCodes.Brfalse, checkFlag),
            il.Create(OpCodes.Ldarg_0),
            il.Create(OpCodes.Ldfld, fSeasEv),
            il.Create(OpCodes.Ldloc_S, vOv),
            il.Create(OpCodes.Ceq),
            il.Create(OpCodes.Stloc_1),
            il.Create(OpCodes.Br, checkFlag)
        };
        foreach (Instruction ins in patch)
            il.InsertBefore(afterInit, ins);
    }

    private static bool HasAnyPixelBotHook(string dllPath)
    {
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? clickTest = asm.MainModule.GetType("ClickTest");
            return clickTest != null && clickTest.Fields.Any(f => f.Name.StartsWith("PB_", StringComparison.Ordinal));
        }
        catch
        {
            return false;
        }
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
