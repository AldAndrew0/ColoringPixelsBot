using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Patcher IL basato su Mono.Cecil dedicato a Coloring Voxels (3D Unity Mono).
/// Hook PB_VoxelHookV1 su Builder, CubeClickable, MainGameCameraManager ed EventManager:
/// - No-Errori live in Builder::SelectCube
/// - Evidenziatore personalizzabile (Grigio/Ciano/Giallo/Anteprima) in CubeClickable::RefreshGraphics
/// - Pennello Largo live (1x1/3x3/5x5) in CubeClickable::Holding
/// - Motore In-Engine a Mouse Libero + background + auto-layer in Builder::Update
/// - Trova Voxel Mancante 3D su MainGameCameraManager
/// - Eventi Stagionali & Anti-Neve live in EventManager::FindCurrentEvent
/// </summary>
internal sealed class VoxelsIlPatcher
{
    private const string FieldNoErrors       = "PB_NoErrors";
    private const string FieldHighlighter    = "PB_Highlighter";
    private const string FieldTick           = "PB_Tick";
    private const string FieldEngineMode     = "PB_EngineMode";
    private const string FieldEngineBudget   = "PB_EngineBudget";
    private const string FieldBrushRadius    = "PB_BrushRadius";
    private const string FieldFocusIdx       = "PB_FocusIdx";
    private const string FieldHighlightStyle = "PB_HighlightStyle";
    private const string FieldLastSeasonal   = "PB_LastSeasonal";
    private const string FieldHookV6         = "PB_VoxelHookV6";
    private const string FieldMatGray        = "PB_MatGray";
    private const string FieldMatCyan        = "PB_MatCyan";
    private const string FieldMatMagenta     = "PB_MatMagenta";
    private const string FieldMatLime        = "PB_MatLime";
    private const string FieldMatViolet      = "PB_MatViolet";
    private const string FieldMatCoral       = "PB_MatCoral";
    private const string FieldMatYellow      = "PB_MatYellow";
    private const string FieldMatBlue        = "PB_MatBlue";

    private const string MethodSyncFlags       = "PB_SyncFlags";
    private const string MethodExportState     = "PB_ExportState";
    private const string MethodInEngineStep    = "PB_InEngineStep";
    private const string MethodApplyBrush      = "PB_ApplyBrush";
    private const string MethodFocusMissing    = "PB_FocusMissingVoxel";
    private const string MethodGetHighMat      = "PB_GetHighlightMaterial";
    private const string MethodColorDistSq     = "PB_ColorDistSq";
    private const string MethodColorSat        = "PB_ColorSat";
    private const string MethodPickAdaptive    = "PB_PickAdaptiveStyle";
    private const string MethodRefreshAdapt    = "PB_RefreshAdaptiveNeighbors";
    private const string MethodReadSeasonal    = "PB_ReadSeasonalOverride";
    private const string MethodApplySeasonal   = "PB_ApplySeasonalOverride";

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

    public VoxelsIlPatcher(SteamGameLocator locator)
    {
        _locator = locator;
    }

    public bool IsHookInstalled(string managedDir)
    {
        string dllPath = Path.Combine(managedDir, "Assembly-CSharp.dll");
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? builder = asm.MainModule.GetType("Builder");
            if (builder == null)
                return false;

            return builder.Fields.Any(f => f.Name == FieldHookV6) &&
                   builder.Methods.Any(m => m.Name == MethodSyncFlags) &&
                   builder.Methods.Any(m => m.Name == MethodExportState) &&
                   builder.Methods.Any(m => m.Name == MethodInEngineStep) &&
                   builder.Methods.Any(m => m.Name == MethodApplyBrush) &&
                   builder.Methods.Any(m => m.Name == MethodFocusMissing) &&
                   builder.Methods.Any(m => m.Name == MethodGetHighMat) &&
                   builder.Methods.Any(m => m.Name == MethodRefreshAdapt) &&
                   builder.Methods.Any(m => m.Name == MethodReadSeasonal) &&
                   builder.Methods.Any(m => m.Name == MethodApplySeasonal);
        }
        catch
        {
            return false;
        }
    }

    public bool InstallOrUpgradeIlHook(string managedDir, out string errorMsg, bool checkGameRunning = true)
    {
        errorMsg = string.Empty;

        if (checkGameRunning && _locator.IsGameRunning(GameTarget.ColoringVoxels))
        {
            errorMsg = "Coloring Voxels è attualmente aperto.";
            return false;
        }

        string dllPath      = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string cleanBackup  = Path.Combine(managedDir, "Assembly-CSharp_PixelBot_Clean.dll");
        string tempPath     = Path.Combine(managedDir, "Assembly-CSharp_PATCHED.dll");

        if (IsHookInstalled(managedDir))
            return true;

        if (!HasAnyPixelBotHook(dllPath))
        {
            // DLL pulita (prima installazione o nuovo aggiornamento Steam): aggiorna sempre il backup pulito!
            File.Copy(dllPath, cleanBackup, overwrite: true);
        }
        else if (!File.Exists(cleanBackup))
        {
            File.Copy(dllPath, cleanBackup, overwrite: false);
        }

        string sourceDll = File.Exists(cleanBackup) ? cleanBackup : dllPath;

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDir);

        try
        {
            using (var asm = AssemblyDefinition.ReadAssembly(sourceDll, new ReaderParameters
            {
                AssemblyResolver = resolver,
                ReadWrite = false
            }))
            {
                ModuleDefinition mod = asm.MainModule;
                TypeDefinition builder = mod.GetType("Builder")
                    ?? throw new InvalidOperationException("Classe Builder non trovata in Coloring Voxels.");
                TypeDefinition cubeClickable = mod.GetType("CubeClickable")
                    ?? throw new InvalidOperationException("Classe CubeClickable non trovata in Coloring Voxels.");
                TypeDefinition cameraMgr = mod.GetType("MainGameCameraManager")
                    ?? throw new InvalidOperationException("Classe MainGameCameraManager non trovata.");
                TypeDefinition eventMgr = mod.GetType("EventManager")
                    ?? throw new InvalidOperationException("Classe EventManager non trovata.");
                TypeDefinition eventDataType = eventMgr.NestedTypes.FirstOrDefault(nt => nt.Name == "EventData")
                    ?? throw new InvalidOperationException("Classe EventManager/EventData non trovata.");

                // Risolvi riferimenti nativi Unity/Mono (mscorlib v4.0 + UnityEngine.CoreModule)
                AssemblyNameReference mscorlibRef = mod.AssemblyReferences.First(r => r.Name == "mscorlib");
                AssemblyDefinition mscorlibAsm = resolver.Resolve(mscorlibRef);
                AssemblyNameReference unityCoreRef = mod.AssemblyReferences.First(r => r.Name == "UnityEngine.CoreModule");
                AssemblyDefinition unityCoreAsm = resolver.Resolve(unityCoreRef);

                TypeDefinition tdFile   = mscorlibAsm.MainModule.GetType("System.IO.File");
                TypeDefinition tdPath   = mscorlibAsm.MainModule.GetType("System.IO.Path");
                TypeDefinition tdInt32  = mscorlibAsm.MainModule.GetType("System.Int32");
                TypeDefinition tdString = mscorlibAsm.MainModule.GetType("System.String");
                TypeDefinition tdMath   = mscorlibAsm.MainModule.GetType("System.Math");

                TypeDefinition tdApp       = unityCoreAsm.MainModule.GetType("UnityEngine.Application");
                TypeDefinition tdObj       = unityCoreAsm.MainModule.GetType("UnityEngine.Object");
                TypeDefinition tdComp      = unityCoreAsm.MainModule.GetType("UnityEngine.Component");
                TypeDefinition tdTransform = unityCoreAsm.MainModule.GetType("UnityEngine.Transform");
                TypeDefinition tdMaterial  = unityCoreAsm.MainModule.GetType("UnityEngine.Material");
                TypeDefinition tdColor     = unityCoreAsm.MainModule.GetType("UnityEngine.Color");
                TypeDefinition tdVec3      = unityCoreAsm.MainModule.GetType("UnityEngine.Vector3");

                TypeReference trBool     = mod.TypeSystem.Boolean;
                TypeReference trInt32    = mod.TypeSystem.Int32;
                TypeReference trSingle   = mod.TypeSystem.Single;
                TypeReference trString   = mod.TypeSystem.String;
                TypeReference trVoid     = mod.TypeSystem.Void;
                TypeReference trMaterial = mod.ImportReference(tdMaterial);
                TypeReference trColor    = mod.ImportReference(tdColor);
                TypeReference trVec3     = mod.ImportReference(tdVec3);

                FieldReference fColR = mod.ImportReference(tdColor.Fields.First(f => f.Name == "r"));
                FieldReference fColG = mod.ImportReference(tdColor.Fields.First(f => f.Name == "g"));
                FieldReference fColB = mod.ImportReference(tdColor.Fields.First(f => f.Name == "b"));

                MethodReference fnFileExists = mod.ImportReference(tdFile.Methods.First(m => m.Name == "Exists" && m.Parameters.Count == 1));
                MethodReference fnFileDelete = mod.ImportReference(tdFile.Methods.First(m => m.Name == "Delete" && m.Parameters.Count == 1));
                MethodReference fnFileRead   = mod.ImportReference(tdFile.Methods.First(m => m.Name == "ReadAllText" && m.Parameters.Count == 1));
                MethodReference fnFileWrite  = mod.ImportReference(tdFile.Methods.First(m => m.Name == "WriteAllText" && m.Parameters.Count == 2));
                MethodReference fnPathComb   = mod.ImportReference(tdPath.Methods.First(m => m.Name == "Combine" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.Name == "String"));
                MethodReference fnIntParse   = mod.ImportReference(tdInt32.Methods.First(m => m.Name == "TryParse" && m.Parameters.Count == 2));
                MethodReference fnIntToStr   = mod.ImportReference(tdInt32.Methods.First(m => m.Name == "ToString" && m.Parameters.Count == 0));
                MethodReference fnStrTrim    = mod.ImportReference(tdString.Methods.First(m => m.Name == "Trim" && m.Parameters.Count == 0));
                MethodReference fnStrConcatA = mod.ImportReference(tdString.Methods.First(m => m.Name == "Concat" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.String[]"));
                MethodReference fnMathAbs    = mod.ImportReference(tdMath.Methods.First(m => m.Name == "Abs" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "Int32"));

                MethodReference fnDataPath   = mod.ImportReference(tdApp.Methods.First(m => m.Name == "get_dataPath"));
                MethodReference fnSetRunBg   = mod.ImportReference(tdApp.Methods.First(m => m.Name == "set_runInBackground"));
                MethodReference fnObjBool    = mod.ImportReference(tdObj.Methods.First(m => m.Name == "op_Implicit" && m.Parameters.Count == 1));
                MethodReference fnGetTrans   = mod.ImportReference(tdComp.Methods.First(m => m.Name == "get_transform"));
                MethodReference fnGetPos     = mod.ImportReference(tdTransform.Methods.First(m => m.Name == "get_position"));
                MethodReference fnMatCtor    = mod.ImportReference(tdMaterial.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "Material"));
                MethodReference fnMatSetCol  = mod.ImportReference(tdMaterial.Methods.First(m => m.Name == "set_color" && m.Parameters.Count == 1));
                MethodReference fnMatGetCol  = mod.ImportReference(tdMaterial.Methods.First(m => m.Name == "get_color" && m.Parameters.Count == 0));
                MethodReference fnColorCtor4 = mod.ImportReference(tdColor.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 4));

                // Helper campi statici su Builder
                FieldDefinition AddStaticField(string name, TypeReference type)
                {
                    var f = new FieldDefinition(name, FieldAttributes.Public | FieldAttributes.Static, type);
                    builder.Fields.Add(f);
                    return f;
                }

                FieldDefinition fldNoErrors       = AddStaticField(FieldNoErrors, trBool);
                FieldDefinition fldHighlighter    = AddStaticField(FieldHighlighter, trBool);
                FieldDefinition fldTick           = AddStaticField(FieldTick, trInt32);
                FieldDefinition fldEngineMode     = AddStaticField(FieldEngineMode, trInt32);
                FieldDefinition fldEngineBudget   = AddStaticField(FieldEngineBudget, trInt32);
                FieldDefinition fldBrushRadius    = AddStaticField(FieldBrushRadius, trInt32);
                FieldDefinition fldFocusIdx       = AddStaticField(FieldFocusIdx, trInt32);
                FieldDefinition fldHighlightStyle = AddStaticField(FieldHighlightStyle, trInt32);
                FieldDefinition fldLastSeasonal   = AddStaticField(FieldLastSeasonal, trInt32);
                AddStaticField(FieldHookV6, trInt32);
                FieldDefinition fldMatGray        = AddStaticField(FieldMatGray, trMaterial);
                FieldDefinition fldMatCyan        = AddStaticField(FieldMatCyan, trMaterial);
                FieldDefinition fldMatMagenta     = AddStaticField(FieldMatMagenta, trMaterial);
                FieldDefinition fldMatLime        = AddStaticField(FieldMatLime, trMaterial);
                FieldDefinition fldMatViolet      = AddStaticField(FieldMatViolet, trMaterial);
                FieldDefinition fldMatCoral       = AddStaticField(FieldMatCoral, trMaterial);
                FieldDefinition fldMatYellow      = AddStaticField(FieldMatYellow, trMaterial);
                FieldDefinition fldMatBlue        = AddStaticField(FieldMatBlue, trMaterial);

                // Riferimenti campi/metodi nativi di Builder, CubeClickable, Camera, EventManager
                FieldDefinition fClickableList = builder.Fields.First(f => f.Name == "clickableObjects");
                FieldDefinition fXBounds       = builder.Fields.First(f => f.Name == "xBounds");
                FieldDefinition fYBounds       = builder.Fields.First(f => f.Name == "yBounds");
                FieldDefinition fZBounds       = builder.Fields.First(f => f.Name == "zBounds");
                FieldDefinition fSelLayer      = builder.Fields.First(f => f.Name == "selectedLayer");
                FieldDefinition fSelCol        = builder.Fields.First(f => f.Name == "selectedCol");
                FieldDefinition fCountsTotal   = builder.Fields.First(f => f.Name == "colourCountsTotal");
                FieldDefinition fGameState     = builder.Fields.First(f => f.Name == "gameState");
                FieldDefinition fAnimating     = builder.Fields.First(f => f.Name == "animatingLayerAppearence");
                FieldDefinition fBaseMat       = builder.Fields.First(f => f.Name == "baseMat");
                FieldDefinition fMats          = builder.Fields.First(f => f.Name == "mats");
                FieldDefinition fMatsIncDef    = builder.Fields.First(f => f.Name == "matsIncorrectDefault");
                FieldDefinition fVoxelProgress = builder.Fields.First(f => f.Name == "voxelProgress");

                MethodDefinition mBuilderGetInst = builder.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mBuilderSetCol  = builder.Methods.First(m => m.Name == "SetCol" && m.Parameters.Count == 1);
                MethodDefinition mBuilderSelect  = builder.Methods.First(m => m.Name == "SelectCube" && m.Parameters.Count == 4);
                MethodDefinition mBuilderRefresh = builder.Methods.First(m => m.Name == "RefreshCubes" && m.Parameters.Count == 0);
                MethodDefinition mBuilderUpdate  = builder.Methods.First(m => m.Name == "Update" && m.Parameters.Count == 0);

                FieldDefinition fCubeX        = cubeClickable.Fields.First(f => f.Name == "x");
                FieldDefinition fCubeY        = cubeClickable.Fields.First(f => f.Name == "y");
                FieldDefinition fCubeZ        = cubeClickable.Fields.First(f => f.Name == "z");
                FieldDefinition fCubeCol      = cubeClickable.Fields.First(f => f.Name == "colIndex");
                FieldDefinition fCubeBurnt    = cubeClickable.Fields.First(f => f.Name == "burnt");
                FieldDefinition fCubeDarkMode = cubeClickable.Fields.First(f => f.Name == "darkMode");
                MethodDefinition mCubeHold    = cubeClickable.Methods.First(m => m.Name == "Holding");
                MethodDefinition mCubeRefr    = cubeClickable.Methods.First(m => m.Name == "RefreshGraphics");

                MethodDefinition mCamGetInst = cameraMgr.Methods.First(m => m.Name == "get_Inst");
                FieldDefinition fCamTarget   = cameraMgr.Fields.First(f => f.Name == "targetPos");
                FieldDefinition fCamScroll   = cameraMgr.Fields.First(f => f.Name == "targetScrollDist");

                MethodDefinition mEvtGetInst = eventMgr.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mEvtFind    = eventMgr.Methods.First(m => m.Name == "FindCurrentEvent");
                MethodDefinition mEvtRefresh = eventMgr.Methods.First(m => m.Name == "RefreshAllGraphics");
                FieldDefinition fEvtEvents   = eventMgr.Fields.First(f => f.Name == "events");
                FieldDefinition fEvtCurrent  = eventMgr.Fields.First(f => f.Name == "currentEvent");
                FieldDefinition fEvtInit     = eventMgr.Fields.First(f => f.Name == "initialised");
                FieldDefinition fEvtActive   = eventMgr.Fields.First(f => f.Name == "eventActive");
                FieldDefinition fEvtDataEnum = eventDataType.Fields.First(f => f.Name == "seasonalEvent");

                // Promuovi SOLO a internal (Assembly) i membri cross-class privati:
                // zero FieldAccessException/MethodAccessException e ZERO impatto sulla serializzazione Unity!
                EnsureInternalAccess(eventDataType);
                EnsureInternalAccess(fCubeX);
                EnsureInternalAccess(fCubeY);
                EnsureInternalAccess(fCubeZ);
                EnsureInternalAccess(fCubeCol);
                EnsureInternalAccess(fCubeBurnt);
                EnsureInternalAccess(fCubeDarkMode);
                EnsureInternalAccess(mCubeRefr);
                EnsureInternalAccess(mCamGetInst);
                EnsureInternalAccess(fCamTarget);
                EnsureInternalAccess(fCamScroll);
                EnsureInternalAccess(mEvtGetInst);
                EnsureInternalAccess(mEvtFind);
                EnsureInternalAccess(mEvtRefresh);
                EnsureInternalAccess(fEvtEvents);
                EnsureInternalAccess(fEvtCurrent);
                EnsureInternalAccess(fEvtInit);
                EnsureInternalAccess(fEvtActive);
                EnsureInternalAccess(fEvtDataEnum);
                EnsureInternalAccess(mBuilderGetInst);
                EnsureInternalAccess(mBuilderSelect);
                EnsureInternalAccess(mBuilderSetCol);
                EnsureInternalAccess(mBuilderRefresh);

                // Riferimenti generici List<CubeClickable> e List<Material>
                var listCubeType = (GenericInstanceType)fClickableList.FieldType;
                TypeDefinition tdListGeneric = listCubeType.ElementType.Resolve();
                MethodReference fnCubeListCount = MakeGenericMethodRef(mod, listCubeType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnCubeListItem  = MakeGenericMethodRef(mod, listCubeType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                var listMatType = (GenericInstanceType)fMatsIncDef.FieldType;
                MethodReference fnMatListCount = MakeGenericMethodRef(mod, listMatType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnMatListItem  = MakeGenericMethodRef(mod, listMatType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));
                MethodReference fnVoxelProgGet = (MethodReference)mBuilderSelect.Body.Instructions
                    .First(i => i.Operand is MethodReference mr && mr.Name == "Get" && mr.DeclaringType.FullName.Contains("Int16")).Operand;

                // ── 1. PB_ReadSeasonalOverride() : int ────────────────────────
                var mReadSeasonal = BuildReadSeasonalMethod(
                    trInt32, trString, fnDataPath, fnPathComb, fnFileExists, fnFileRead, fnStrTrim, fnIntParse);
                builder.Methods.Add(mReadSeasonal);

                // ── 2. PB_ApplySeasonalOverride(EventManager) : bool ──────────
                var mApplySeasonal = BuildApplySeasonalMethod(
                    trBool, trInt32, eventMgr, eventDataType,
                    mReadSeasonal, fEvtEvents, fEvtCurrent, fEvtInit, fEvtActive, fEvtDataEnum, mEvtRefresh);
                builder.Methods.Add(mApplySeasonal);

                // ── 3a. PB_ColorDistSq + PB_ColorSat + PB_PickAdaptiveStyle + PB_RefreshAdaptiveNeighbors
                var mColorDistSq = BuildColorDistSqMethod(trSingle);
                builder.Methods.Add(mColorDistSq);

                var mColorSat = BuildColorSatMethod(trSingle);
                builder.Methods.Add(mColorSat);

                var mPickAdaptive = BuildPickAdaptiveStyleMethod(
                    trInt32, trSingle, trMaterial, trColor, builder, cubeClickable,
                    fVoxelProgress, fMats, fXBounds, fYBounds, fZBounds,
                    fCubeX, fCubeY, fCubeZ, fCubeDarkMode,
                    fnVoxelProgGet, fnMatListCount, fnMatListItem, fnObjBool, fnMatGetCol,
                    fColR, fColG, fColB, mColorDistSq, mColorSat);
                builder.Methods.Add(mPickAdaptive);

                var mRefreshAdapt = BuildRefreshAdaptiveNeighborsMethod(
                    trVoid, trInt32, cubeClickable,
                    fldHighlighter, fldHighlightStyle, fClickableList, fSelCol,
                    fCubeX, fCubeY, fCubeZ, fCubeCol, fCubeBurnt,
                    fnCubeListCount, fnCubeListItem, fnMathAbs, mCubeRefr);
                builder.Methods.Add(mRefreshAdapt);

                // ── 3b. PB_GetHighlightMaterial(Material, CubeClickable) : Material
                var mGetHighMat = BuildGetHighlightMaterialMethod(
                    trMaterial, trInt32, cubeClickable,
                    fldHighlighter, fldHighlightStyle,
                    fldMatGray, fldMatCyan, fldMatMagenta, fldMatLime, fldMatViolet,
                    fldMatCoral, fldMatYellow, fldMatBlue,
                    mBuilderGetInst, fBaseMat, mPickAdaptive,
                    fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4);
                builder.Methods.Add(mGetHighMat);

                // ── 4. PB_ExportState() : void ────────────────────────────────
                var mExportState = BuildExportStateMethod(
                    trVoid, trInt32, trString, cubeClickable,
                    fXBounds, fYBounds, fZBounds, fSelLayer, fSelCol, fCountsTotal, fClickableList,
                    fCubeBurnt, fCubeCol, fnCubeListCount, fnCubeListItem,
                    fnDataPath, fnPathComb, fnFileWrite, fnIntToStr, fnStrConcatA);
                builder.Methods.Add(mExportState);

                // ── 5. PB_FocusMissingVoxel() : void ──────────────────────────
                var mFocusMissing = BuildFocusMissingMethod(
                    trVoid, trInt32, trVec3, cubeClickable, cameraMgr,
                    fldFocusIdx, fClickableList, fSelCol, fCubeBurnt, fCubeCol,
                    fnCubeListCount, fnCubeListItem, fnObjBool, fnGetTrans, fnGetPos,
                    mCamGetInst, fCamTarget, fCamScroll);
                builder.Methods.Add(mFocusMissing);

                // ── 6. PB_ApplyBrush(int cx, int cy, int cz) : void ───────────
                var mApplyBrush = BuildApplyBrushMethod(
                    trVoid, trInt32, cubeClickable,
                    fldBrushRadius, fAnimating, fGameState, fClickableList, fSelCol,
                    fCubeX, fCubeY, fCubeZ, fCubeCol, fCubeBurnt,
                    fnCubeListCount, fnCubeListItem, fnMathAbs, mBuilderSelect);
                builder.Methods.Add(mApplyBrush);

                // ── 7. PB_InEngineStep() : void ───────────────────────────────
                var mInEngineStep = BuildInEngineStepMethod(
                    trVoid, trInt32, trString, cubeClickable,
                    fldEngineMode, fldEngineBudget, fAnimating, fGameState, fClickableList, fSelCol,
                    fCubeX, fCubeY, fCubeZ, fCubeCol, fCubeBurnt,
                    fnCubeListCount, fnCubeListItem, mBuilderSetCol, mBuilderSelect,
                    fnDataPath, fnPathComb, fnFileExists, fnFileDelete);
                builder.Methods.Add(mInEngineStep);

                // ── 8. PB_SyncFlags() : void ──────────────────────────────────
                var mSyncFlags = BuildSyncFlagsMethod(
                    trVoid, trBool, trInt32, trString, eventMgr,
                    fldNoErrors, fldHighlighter, fldTick, fldEngineMode, fldEngineBudget,
                    fldBrushRadius, fldHighlightStyle, fldLastSeasonal,
                    fnDataPath, fnPathComb, fnFileExists, fnFileDelete, fnFileRead, fnStrTrim, fnIntParse,
                    fnSetRunBg, fnObjBool, mBuilderRefresh, mExportState, mFocusMissing,
                    mReadSeasonal, mEvtGetInst, mEvtFind);
                builder.Methods.Add(mSyncFlags);

                // ── 9. Patch Builder::Update() ────────────────────────────────
                ExpandShortBranches(mBuilderUpdate.Body);
                PatchBuilderUpdate(mBuilderUpdate, mSyncFlags, mInEngineStep);

                // ── 10. Patch Builder::SelectCube() (No-Errori + Refresh Adattivo live) ───
                ExpandShortBranches(mBuilderSelect.Body);
                PatchBuilderSelectCube(mBuilderSelect, fldNoErrors, fSelCol, mRefreshAdapt);

                // ── 11. Patch CubeClickable::Holding() (Pennello Largo) ───────
                ExpandShortBranches(mCubeHold.Body);
                PatchCubeClickableHolding(mCubeHold, mBuilderGetInst, fCubeX, fCubeY, fCubeZ, mApplyBrush);

                // ── 12. Patch CubeClickable::RefreshGraphics() (Evidenziatore) ─
                ExpandShortBranches(mCubeRefr.Body);
                PatchCubeClickableRefreshGraphics(mCubeRefr, mGetHighMat);

                // ── 13. Patch EventManager::FindCurrentEvent() (Eventi) ───────
                ExpandShortBranches(mEvtFind.Body);
                PatchEventManagerFindCurrentEvent(mEvtFind, mApplySeasonal);

                asm.Write(tempPath);
            }

            File.Copy(tempPath, dllPath, overwrite: true);
            try { File.Delete(tempPath); } catch { }
            return true;
        }
        catch (Exception ex)
        {
            errorMsg = ex.Message;
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            return false;
        }
    }

    private static MethodReference MakeGenericMethodRef(ModuleDefinition mod, GenericInstanceType owner, MethodDefinition method)
    {
        var mr = new MethodReference(method.Name, method.ReturnType, owner)
        {
            HasThis = method.HasThis,
            ExplicitThis = method.ExplicitThis,
            CallingConvention = method.CallingConvention
        };
        foreach (var p in method.Parameters)
            mr.Parameters.Add(new ParameterDefinition(p.ParameterType));
        return mod.ImportReference(mr);
    }

    private static MethodDefinition BuildReadSeasonalMethod(
        TypeReference trInt32, TypeReference trString,
        MethodReference fnDataPath, MethodReference fnPathComb,
        MethodReference fnFileExists, MethodReference fnFileRead,
        MethodReference fnStrTrim, MethodReference fnIntParse)
    {
        var m = new MethodDefinition(MethodReadSeasonal, MethodAttributes.Public | MethodAttributes.Static, trInt32);
        m.Body.InitLocals = true;
        var vPath = new VariableDefinition(trString);
        var vVal  = new VariableDefinition(trInt32);
        m.Body.Variables.Add(vPath);
        m.Body.Variables.Add(vVal);

        var il = m.Body.GetILProcessor();
        var lblAuto = il.Create(OpCodes.Ldc_I4_M1);

        // path = Path.Combine(Path.Combine(Application.dataPath, "Managed"), "pb_seasonal.cfg");
        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldstr, SeasonalCfgFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblAuto));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileRead));
        il.Append(il.Create(OpCodes.Callvirt, fnStrTrim));
        il.Append(il.Create(OpCodes.Ldloca, vVal));
        il.Append(il.Create(OpCodes.Call, fnIntParse));
        il.Append(il.Create(OpCodes.Brfalse, lblAuto));

        il.Append(il.Create(OpCodes.Ldloc, vVal));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblAuto));

        il.Append(il.Create(OpCodes.Ldloc, vVal));
        il.Append(il.Create(OpCodes.Ldc_I4_6));
        il.Append(il.Create(OpCodes.Bgt, lblAuto));

        il.Append(il.Create(OpCodes.Ldloc, vVal));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblAuto);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildApplySeasonalMethod(
        TypeReference trBool, TypeReference trInt32,
        TypeDefinition eventMgr, TypeDefinition eventDataType,
        MethodDefinition mReadSeasonal,
        FieldDefinition fEvtEvents, FieldDefinition fEvtCurrent,
        FieldDefinition fEvtInit, FieldDefinition fEvtActive,
        FieldDefinition fEvtDataEnum, MethodDefinition mEvtRefresh)
    {
        var m = new MethodDefinition(MethodApplySeasonal, MethodAttributes.Public | MethodAttributes.Static, trBool);
        m.Parameters.Add(new ParameterDefinition("mgr", ParameterAttributes.None, eventMgr));
        m.Body.InitLocals = true;
        var vOv   = new VariableDefinition(trInt32);
        var vIdx  = new VariableDefinition(trInt32);
        var vItem = new VariableDefinition(eventDataType);
        m.Body.Variables.Add(vOv);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vItem);

        var il = m.Body.GetILProcessor();
        var lblRetFalse = il.Create(OpCodes.Ldc_I4_0);
        var lblForceNone = il.Create(OpCodes.Ldarg_0);
        var lblLoopCheck = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopBody  = il.Create(OpCodes.Ldarg_0);
        var lblLoopNext  = il.Create(OpCodes.Ldloc, vIdx);

        il.Append(il.Create(OpCodes.Call, mReadSeasonal));
        il.Append(il.Create(OpCodes.Stloc, vOv));

        // if (ov < 0) return false;
        il.Append(il.Create(OpCodes.Ldloc, vOv));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRetFalse));

        // if (ov == 0) goto lblForceNone;
        il.Append(il.Create(OpCodes.Ldloc, vOv));
        il.Append(il.Create(OpCodes.Brfalse, lblForceNone));

        // if (mgr.events == null) goto lblForceNone;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Brfalse, lblForceNone));

        // for (int i = 0; i < mgr.events.Length; i++)
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblLoopCheck));

        il.Append(lblLoopBody);
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Ldelem_Ref));
        il.Append(il.Create(OpCodes.Stloc, vItem));

        il.Append(il.Create(OpCodes.Ldloc, vItem));
        il.Append(il.Create(OpCodes.Brfalse, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vItem));
        il.Append(il.Create(OpCodes.Ldfld, fEvtDataEnum));
        il.Append(il.Create(OpCodes.Ldloc, vOv));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        // Match! mgr.currentEvent = item; initialised = true; eventActive = true; RefreshAllGraphics(); return true;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vItem));
        il.Append(il.Create(OpCodes.Stfld, fEvtCurrent));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fEvtInit));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fEvtActive));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Callvirt, mEvtRefresh));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblLoopNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblLoopCheck);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Ldlen));
        il.Append(il.Create(OpCodes.Conv_I4));
        il.Append(il.Create(OpCodes.Blt, lblLoopBody));

        // Force None
        il.Append(lblForceNone);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fEvtInit));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldnull));
        il.Append(il.Create(OpCodes.Stfld, fEvtCurrent));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fEvtActive));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Callvirt, mEvtRefresh));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetFalse);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildColorDistSqMethod(TypeReference trSingle)
    {
        // public static float PB_ColorDistSq(float r1, float g1, float b1, float r2, float g2, float b2)
        var m = new MethodDefinition(MethodColorDistSq, MethodAttributes.Public | MethodAttributes.Static, trSingle);
        m.Parameters.Add(new ParameterDefinition("r1", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("g1", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("b1", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("r2", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("g2", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("b2", ParameterAttributes.None, trSingle));
        m.Body.InitLocals = true;
        var vDr = new VariableDefinition(trSingle);
        var vDg = new VariableDefinition(trSingle);
        var vDb = new VariableDefinition(trSingle);
        m.Body.Variables.Add(vDr);
        m.Body.Variables.Add(vDg);
        m.Body.Variables.Add(vDb);

        var il = m.Body.GetILProcessor();
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldarg_3)); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Stloc, vDr));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldarg_S, m.Parameters[4])); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Stloc, vDg));
        il.Append(il.Create(OpCodes.Ldarg_2)); il.Append(il.Create(OpCodes.Ldarg_S, m.Parameters[5])); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Stloc, vDb));

        il.Append(il.Create(OpCodes.Ldc_R4, 2.0f)); il.Append(il.Create(OpCodes.Ldloc, vDr)); il.Append(il.Create(OpCodes.Mul)); il.Append(il.Create(OpCodes.Ldloc, vDr)); il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldc_R4, 4.0f)); il.Append(il.Create(OpCodes.Ldloc, vDg)); il.Append(il.Create(OpCodes.Mul)); il.Append(il.Create(OpCodes.Ldloc, vDg)); il.Append(il.Create(OpCodes.Mul)); il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldc_R4, 3.0f)); il.Append(il.Create(OpCodes.Ldloc, vDb)); il.Append(il.Create(OpCodes.Mul)); il.Append(il.Create(OpCodes.Ldloc, vDb)); il.Append(il.Create(OpCodes.Mul)); il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildColorSatMethod(TypeReference trSingle)
    {
        // public static float PB_ColorSat(float r, float g, float b) => max(r,g,b) - min(r,g,b)
        var m = new MethodDefinition(MethodColorSat, MethodAttributes.Public | MethodAttributes.Static, trSingle);
        m.Parameters.Add(new ParameterDefinition("r", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("g", ParameterAttributes.None, trSingle));
        m.Parameters.Add(new ParameterDefinition("b", ParameterAttributes.None, trSingle));
        m.Body.InitLocals = true;
        var vMax = new VariableDefinition(trSingle);
        var vMin = new VariableDefinition(trSingle);
        m.Body.Variables.Add(vMax);
        m.Body.Variables.Add(vMin);

        var il = m.Body.GetILProcessor();
        var lblNoGMax = il.Create(OpCodes.Ldarg_2);
        var lblNoBMax = il.Create(OpCodes.Ldarg_0);
        var lblNoGMin = il.Create(OpCodes.Ldarg_2);
        var lblNoBMin = il.Create(OpCodes.Ldloc, vMax);

        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Stloc, vMax));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldloc, vMax)); il.Append(il.Create(OpCodes.Ble_Un, lblNoGMax));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Stloc, vMax));
        il.Append(lblNoGMax); il.Append(il.Create(OpCodes.Ldloc, vMax)); il.Append(il.Create(OpCodes.Ble_Un, lblNoBMax));
        il.Append(il.Create(OpCodes.Ldarg_2)); il.Append(il.Create(OpCodes.Stloc, vMax));
        il.Append(lblNoBMax); il.Append(il.Create(OpCodes.Stloc, vMin));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldloc, vMin)); il.Append(il.Create(OpCodes.Bge_Un, lblNoGMin));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Stloc, vMin));
        il.Append(lblNoGMin); il.Append(il.Create(OpCodes.Ldloc, vMin)); il.Append(il.Create(OpCodes.Bge_Un, lblNoBMin));
        il.Append(il.Create(OpCodes.Ldarg_2)); il.Append(il.Create(OpCodes.Stloc, vMin));
        il.Append(lblNoBMin); il.Append(il.Create(OpCodes.Ldloc, vMin)); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildPickAdaptiveStyleMethod(
        TypeReference trInt32, TypeReference trSingle, TypeReference trMaterial, TypeReference trColor,
        TypeDefinition builderType, TypeDefinition cubeClickable,
        FieldDefinition fVoxelProgress, FieldDefinition fMats,
        FieldDefinition fXBounds, FieldDefinition fYBounds, FieldDefinition fZBounds,
        FieldDefinition fCubeX, FieldDefinition fCubeY, FieldDefinition fCubeZ, FieldDefinition fCubeDarkMode,
        MethodReference fnVoxelProgGet, MethodReference fnMatListCount, MethodReference fnMatListItem,
        MethodReference fnObjBool, MethodReference fnMatGetCol,
        FieldReference fColR, FieldReference fColG, FieldReference fColB,
        MethodDefinition mColorDistSq, MethodDefinition mColorSat)
    {
        // public static int PB_PickAdaptiveStyle(Builder b, CubeClickable cube) -> 0..5 (Cyan, Magenta, Lime, Coral, Yellow, Blue)
        var m = new MethodDefinition(MethodPickAdaptive, MethodAttributes.Public | MethodAttributes.Static, trInt32);
        m.Parameters.Add(new ParameterDefinition("b", ParameterAttributes.None, builderType));
        m.Parameters.Add(new ParameterDefinition("cube", ParameterAttributes.None, cubeClickable));
        m.Body.InitLocals = true;

        var vM0        = new VariableDefinition(trSingle);
        var vM1        = new VariableDefinition(trSingle);
        var vM2        = new VariableDefinition(trSingle);
        var vM3        = new VariableDefinition(trSingle);
        var vM4        = new VariableDefinition(trSingle);
        var vM5        = new VariableDefinition(trSingle);
        var vSamples   = new VariableDefinition(trInt32);
        var vMatsCount = new VariableDefinition(trInt32);
        var vCx        = new VariableDefinition(trInt32);
        var vCy        = new VariableDefinition(trInt32);
        var vCz        = new VariableDefinition(trInt32);
        var vDy        = new VariableDefinition(trInt32);
        var vDx        = new VariableDefinition(trInt32);
        var vDz        = new VariableDefinition(trInt32);
        var vNy        = new VariableDefinition(trInt32);
        var vNx        = new VariableDefinition(trInt32);
        var vNz        = new VariableDefinition(trInt32);
        var vProg      = new VariableDefinition(trInt32);
        var vMat       = new VariableDefinition(trMaterial);
        var vCol       = new VariableDefinition(trColor);
        var vNr        = new VariableDefinition(trSingle);
        var vNg        = new VariableDefinition(trSingle);
        var vNb        = new VariableDefinition(trSingle);
        var vW         = new VariableDefinition(trSingle);
        var vDist      = new VariableDefinition(trSingle);
        var vBestVal   = new VariableDefinition(trSingle);
        var vBestIdx   = new VariableDefinition(trInt32);
        var vBaseMin   = new VariableDefinition(trSingle);

        foreach (var v in new[] { vM0, vM1, vM2, vM3, vM4, vM5, vSamples, vMatsCount, vCx, vCy, vCz, vDy, vDx, vDz, vNy, vNx, vNz, vProg, vMat, vCol, vNr, vNg, vNb, vW, vDist, vBestVal, vBestIdx, vBaseMin })
            m.Body.Variables.Add(v);

        var il = m.Body.GetILProcessor();

        (float r, float g, float b, VariableDefinition mVar)[] cands =
        {
            (0.12f, 0.90f, 0.98f, vM0), // 0: Ciano Elettrico
            (1.00f, 0.18f, 0.96f, vM1), // 1: Magenta Neon
            (0.61f, 1.00f, 0.10f, vM2), // 2: Lime Acido
            (1.00f, 0.16f, 0.18f, vM3), // 3: Rosso Corallo
            (1.00f, 0.92f, 0.00f, vM4), // 4: Giallo Solare
            (0.20f, 0.42f, 1.00f, vM5)  // 5: Blu Elettrico
        };

        void EmitUpdateCands()
        {
            foreach (var c in cands)
            {
                var lblSkip = il.Create(OpCodes.Nop);
                il.Append(il.Create(OpCodes.Ldc_R4, c.r));
                il.Append(il.Create(OpCodes.Ldc_R4, c.g));
                il.Append(il.Create(OpCodes.Ldc_R4, c.b));
                il.Append(il.Create(OpCodes.Ldloc, vNr));
                il.Append(il.Create(OpCodes.Ldloc, vNg));
                il.Append(il.Create(OpCodes.Ldloc, vNb));
                il.Append(il.Create(OpCodes.Call, mColorDistSq));
                il.Append(il.Create(OpCodes.Ldloc, vW));
                il.Append(il.Create(OpCodes.Mul));
                il.Append(il.Create(OpCodes.Stloc, vDist));
                il.Append(il.Create(OpCodes.Ldloc, vDist));
                il.Append(il.Create(OpCodes.Ldloc, c.mVar));
                il.Append(il.Create(OpCodes.Bge_Un, lblSkip));
                il.Append(il.Create(OpCodes.Ldloc, vDist));
                il.Append(il.Create(OpCodes.Stloc, c.mVar));
                il.Append(lblSkip);
            }
        }

        // Init m0..m5 = 99f, vBaseMin = 99f, samples = 0
        foreach (var c in cands)
        {
            il.Append(il.Create(OpCodes.Ldc_R4, 99.0f));
            il.Append(il.Create(OpCodes.Stloc, c.mVar));
        }
        il.Append(il.Create(OpCodes.Ldc_R4, 99.0f));
        il.Append(il.Create(OpCodes.Stloc, vBaseMin));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vSamples));

        var lblAfterScan = il.Create(OpCodes.Nop);

        // Guardie null su b, cube, voxelProgress, mats
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Brfalse, lblAfterScan));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Brfalse, lblAfterScan));
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fVoxelProgress)); il.Append(il.Create(OpCodes.Brfalse, lblAfterScan));
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fMats));          il.Append(il.Create(OpCodes.Brfalse, lblAfterScan));

        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fMats)); il.Append(il.Create(OpCodes.Callvirt, fnMatListCount)); il.Append(il.Create(OpCodes.Stloc, vMatsCount));
        il.Append(il.Create(OpCodes.Ldloc, vMatsCount)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Ble, lblAfterScan));

        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldfld, fCubeX)); il.Append(il.Create(OpCodes.Stloc, vCx));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldfld, fCubeY)); il.Append(il.Create(OpCodes.Stloc, vCy));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldfld, fCubeZ)); il.Append(il.Create(OpCodes.Stloc, vCz));

        // 3D scan: dy in [-1..1], dx in [-2..2], dz in [-2..2]
        var lblDyCheck = il.Create(OpCodes.Ldloc, vDy);
        var lblDyBody  = il.Create(OpCodes.Ldloc, vCy);
        var lblDyInc   = il.Create(OpCodes.Ldloc, vDy);

        var lblDxCheck = il.Create(OpCodes.Ldloc, vDx);
        var lblDxBody  = il.Create(OpCodes.Ldloc, vCx);
        var lblDxInc   = il.Create(OpCodes.Ldloc, vDx);

        var lblDzCheck = il.Create(OpCodes.Ldloc, vDz);
        var lblDzBody  = il.Create(OpCodes.Ldloc, vDx);
        var lblDzInc   = il.Create(OpCodes.Ldloc, vDz);

        il.Append(il.Create(OpCodes.Ldc_I4_M1)); il.Append(il.Create(OpCodes.Stloc, vDy));
        il.Append(il.Create(OpCodes.Br, lblDyCheck));

        il.Append(lblDyBody);
        il.Append(il.Create(OpCodes.Ldloc, vDy)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vNy));
        il.Append(il.Create(OpCodes.Ldloc, vNy)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Blt, lblDyInc));
        il.Append(il.Create(OpCodes.Ldloc, vNy)); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fYBounds)); il.Append(il.Create(OpCodes.Bge, lblDyInc));

        il.Append(il.Create(OpCodes.Ldc_I4, -2)); il.Append(il.Create(OpCodes.Stloc, vDx));
        il.Append(il.Create(OpCodes.Br, lblDxCheck));

        il.Append(lblDxBody);
        il.Append(il.Create(OpCodes.Ldloc, vDx)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vNx));
        il.Append(il.Create(OpCodes.Ldloc, vNx)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Blt, lblDxInc));
        il.Append(il.Create(OpCodes.Ldloc, vNx)); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fXBounds)); il.Append(il.Create(OpCodes.Bge, lblDxInc));

        il.Append(il.Create(OpCodes.Ldc_I4, -2)); il.Append(il.Create(OpCodes.Stloc, vDz));
        il.Append(il.Create(OpCodes.Br, lblDzCheck));

        // Body dz: skip (0,0,0)
        il.Append(lblDzBody);
        var lblNotSelf = il.Create(OpCodes.Ldloc, vCz);
        il.Append(il.Create(OpCodes.Brtrue, lblNotSelf));
        il.Append(il.Create(OpCodes.Ldloc, vDy)); il.Append(il.Create(OpCodes.Brtrue, lblNotSelf));
        il.Append(il.Create(OpCodes.Ldloc, vDz)); il.Append(il.Create(OpCodes.Brfalse, lblDzInc));

        il.Append(lblNotSelf);
        il.Append(il.Create(OpCodes.Ldloc, vDz)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vNz));
        il.Append(il.Create(OpCodes.Ldloc, vNz)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Blt, lblDzInc));
        il.Append(il.Create(OpCodes.Ldloc, vNz)); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fZBounds)); il.Append(il.Create(OpCodes.Bge, lblDzInc));

        // p = voxelProgress[nx, ny, nz]
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fVoxelProgress));
        il.Append(il.Create(OpCodes.Ldloc, vNx)); il.Append(il.Create(OpCodes.Ldloc, vNy)); il.Append(il.Create(OpCodes.Ldloc, vNz));
        il.Append(il.Create(OpCodes.Call, fnVoxelProgGet));
        il.Append(il.Create(OpCodes.Stloc, vProg));

        il.Append(il.Create(OpCodes.Ldloc, vProg)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Blt, lblDzInc));
        il.Append(il.Create(OpCodes.Ldloc, vProg)); il.Append(il.Create(OpCodes.Ldloc, vMatsCount)); il.Append(il.Create(OpCodes.Bge, lblDzInc));

        // pm = b.mats[p]; if (!pm) continue;
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fMats));
        il.Append(il.Create(OpCodes.Ldloc, vProg));
        il.Append(il.Create(OpCodes.Callvirt, fnMatListItem));
        il.Append(il.Create(OpCodes.Stloc, vMat));
        il.Append(il.Create(OpCodes.Ldloc, vMat)); il.Append(il.Create(OpCodes.Call, fnObjBool)); il.Append(il.Create(OpCodes.Brfalse, lblDzInc));

        // nc = pm.color
        il.Append(il.Create(OpCodes.Ldloc, vMat)); il.Append(il.Create(OpCodes.Callvirt, fnMatGetCol)); il.Append(il.Create(OpCodes.Stloc, vCol));
        il.Append(il.Create(OpCodes.Ldloc, vCol)); il.Append(il.Create(OpCodes.Ldfld, fColR)); il.Append(il.Create(OpCodes.Stloc, vNr));
        il.Append(il.Create(OpCodes.Ldloc, vCol)); il.Append(il.Create(OpCodes.Ldfld, fColG)); il.Append(il.Create(OpCodes.Stloc, vNg));
        il.Append(il.Create(OpCodes.Ldloc, vCol)); il.Append(il.Create(OpCodes.Ldfld, fColB)); il.Append(il.Create(OpCodes.Stloc, vNb));

        // weight = (|dx|<=1 && |dz|<=1) ? 1.0f : 1.40f
        // Trigger basso contrasto SOLO sui vicini visibili a diretto contatto sullo stesso layer (dy==0 && |dx|<=1 && |dz|<=1)
        // con saturazione bassa (sat < 0.24: bianco/grigio/argento/beige) e vicini al grigio base (dist < 0.75)!
        var lblScoreVoxel = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldc_R4, 1.40f)); il.Append(il.Create(OpCodes.Stloc, vW));
        il.Append(il.Create(OpCodes.Ldloc, vDx)); il.Append(il.Create(OpCodes.Ldc_I4_M1)); il.Append(il.Create(OpCodes.Blt, lblScoreVoxel));
        il.Append(il.Create(OpCodes.Ldloc, vDx)); il.Append(il.Create(OpCodes.Ldc_I4_1));  il.Append(il.Create(OpCodes.Bgt, lblScoreVoxel));
        il.Append(il.Create(OpCodes.Ldloc, vDz)); il.Append(il.Create(OpCodes.Ldc_I4_M1)); il.Append(il.Create(OpCodes.Blt, lblScoreVoxel));
        il.Append(il.Create(OpCodes.Ldloc, vDz)); il.Append(il.Create(OpCodes.Ldc_I4_1));  il.Append(il.Create(OpCodes.Bgt, lblScoreVoxel));
        il.Append(il.Create(OpCodes.Ldc_R4, 1.00f)); il.Append(il.Create(OpCodes.Stloc, vW));

        // Ignora i layer sotto/sopra per il trigger (evita falsi positivi da voxel nascosti sotto!)
        il.Append(il.Create(OpCodes.Ldloc, vDy)); il.Append(il.Create(OpCodes.Brtrue, lblScoreVoxel));

        // Ignora colori vividi/saturi (rosso/arancio/blu/verde contrastano già benissimo col grigio)
        il.Append(il.Create(OpCodes.Ldloc, vNr)); il.Append(il.Create(OpCodes.Ldloc, vNg)); il.Append(il.Create(OpCodes.Ldloc, vNb));
        il.Append(il.Create(OpCodes.Call, mColorSat));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.24f));
        il.Append(il.Create(OpCodes.Bge_Un, lblScoreVoxel));

        // Controlla distanza dal grigio base Voxels (0.66, 0.72, 0.80)
        il.Append(il.Create(OpCodes.Ldc_R4, 0.66f)); il.Append(il.Create(OpCodes.Ldc_R4, 0.72f)); il.Append(il.Create(OpCodes.Ldc_R4, 0.80f));
        il.Append(il.Create(OpCodes.Ldloc, vNr)); il.Append(il.Create(OpCodes.Ldloc, vNg)); il.Append(il.Create(OpCodes.Ldloc, vNb));
        il.Append(il.Create(OpCodes.Call, mColorDistSq));
        il.Append(il.Create(OpCodes.Stloc, vDist));
        il.Append(il.Create(OpCodes.Ldloc, vDist)); il.Append(il.Create(OpCodes.Ldc_R4, 0.75f)); il.Append(il.Create(OpCodes.Bge_Un, lblScoreVoxel));

        // Basso contrasto rilevato sullo stesso layer! Segna vSamples = 1 (flag trigger)
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Stloc, vSamples));

        il.Append(lblScoreVoxel);
        EmitUpdateCands();

        il.Append(lblDzInc);
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vDz));
        il.Append(lblDzCheck);
        il.Append(il.Create(OpCodes.Ldc_I4_2)); il.Append(il.Create(OpCodes.Ble, lblDzBody));

        il.Append(lblDxInc);
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vDx));
        il.Append(lblDxCheck);
        il.Append(il.Create(OpCodes.Ldc_I4_2)); il.Append(il.Create(OpCodes.Ble, lblDxBody));

        il.Append(lblDyInc);
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vDy));
        il.Append(lblDyCheck);
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Ble, lblDyBody));

        il.Append(lblAfterScan);

        // Di base resta GRIGIO (-1): cambia colore SOLO se un vicino visibile sullo stesso layer ha basso contrasto col grigio!
        var lblRetGray = il.Create(OpCodes.Ldc_I4_M1);
        il.Append(il.Create(OpCodes.Ldloc, vSamples)); il.Append(il.Create(OpCodes.Brfalse, lblRetGray));

        // Serve cambiare colore: valuta anche il tono dei voxel non colorati (darkMode ? 0.25 : 0.88) come vincolo secondario (1.25x)
        var lblLightBg = il.Create(OpCodes.Ldc_R4, 0.88f);
        var lblBgSet   = il.Create(OpCodes.Stloc, vNr);
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Brfalse, lblLightBg));
        il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Ldfld, fCubeDarkMode)); il.Append(il.Create(OpCodes.Brfalse, lblLightBg));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.25f)); il.Append(il.Create(OpCodes.Br, lblBgSet));
        il.Append(lblLightBg);
        il.Append(lblBgSet);
        il.Append(il.Create(OpCodes.Ldloc, vNr)); il.Append(il.Create(OpCodes.Stloc, vNg));
        il.Append(il.Create(OpCodes.Ldloc, vNr)); il.Append(il.Create(OpCodes.Stloc, vNb));
        il.Append(il.Create(OpCodes.Ldc_R4, 1.25f)); il.Append(il.Create(OpCodes.Stloc, vW));
        EmitUpdateCands();

        // argmax(vM0..vM5)
        il.Append(il.Create(OpCodes.Ldloc, vM0)); il.Append(il.Create(OpCodes.Stloc, vBestVal));
        il.Append(il.Create(OpCodes.Ldc_I4_0));   il.Append(il.Create(OpCodes.Stloc, vBestIdx));
        for (int ci = 1; ci < cands.Length; ci++)
        {
            var lblSkipBeat = il.Create(OpCodes.Nop);
            il.Append(il.Create(OpCodes.Ldloc, cands[ci].mVar));
            il.Append(il.Create(OpCodes.Ldloc, vBestVal));
            il.Append(il.Create(OpCodes.Ble_Un, lblSkipBeat));
            il.Append(il.Create(OpCodes.Ldloc, cands[ci].mVar));
            il.Append(il.Create(OpCodes.Stloc, vBestVal));
            il.Append(il.Create(OpCodes.Ldc_I4, ci));
            il.Append(il.Create(OpCodes.Stloc, vBestIdx));
            il.Append(lblSkipBeat);
        }

        il.Append(il.Create(OpCodes.Ldloc, vBestIdx));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetGray);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildRefreshAdaptiveNeighborsMethod(
        TypeReference trVoid, TypeReference trInt32, TypeDefinition cubeClickable,
        FieldDefinition fldHighlighter, FieldDefinition fldHighlightStyle,
        FieldDefinition fClickableList, FieldDefinition fSelCol,
        FieldDefinition fCubeX, FieldDefinition fCubeY, FieldDefinition fCubeZ,
        FieldDefinition fCubeCol, FieldDefinition fCubeBurnt,
        MethodReference fnCubeListCount, MethodReference fnCubeListItem,
        MethodReference fnMathAbs, MethodDefinition mCubeRefr)
    {
        // public void PB_RefreshAdaptiveNeighbors(int cx, int cy, int cz)
        var m = new MethodDefinition(MethodRefreshAdapt, MethodAttributes.Public, trVoid);
        m.Parameters.Add(new ParameterDefinition("cx", ParameterAttributes.None, trInt32));
        m.Parameters.Add(new ParameterDefinition("cy", ParameterAttributes.None, trInt32));
        m.Parameters.Add(new ParameterDefinition("cz", ParameterAttributes.None, trInt32));
        m.Body.InitLocals = true;
        var vIdx  = new VariableDefinition(trInt32);
        var vCube = new VariableDefinition(cubeClickable);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vCube);

        var il = m.Body.GetILProcessor();
        var lblRet      = il.Create(OpCodes.Ret);
        var lblLoopChk  = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopBody = il.Create(OpCodes.Ldarg_0);
        var lblLoopNext = il.Create(OpCodes.Ldloc, vIdx);

        // Fast exit: solo quando Evidenziatore è attivo in modalità Adattiva (Style == 5)
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlighter)); il.Append(il.Create(OpCodes.Brfalse, lblRet));
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlightStyle)); il.Append(il.Create(OpCodes.Ldc_I4_5)); il.Append(il.Create(OpCodes.Bne_Un, lblRet));
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fClickableList)); il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblLoopChk));

        il.Append(lblLoopBody);
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListItem));
        il.Append(il.Create(OpCodes.Stloc, vCube));

        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Brfalse, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Ldfld, fCubeBurnt)); il.Append(il.Create(OpCodes.Brtrue, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        // |c.x - cx| <= 2 && |c.y - cy| <= 1 && |c.z - cz| <= 2
        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Ldfld, fCubeX)); il.Append(il.Create(OpCodes.Ldarg_1)); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Call, fnMathAbs)); il.Append(il.Create(OpCodes.Ldc_I4_2)); il.Append(il.Create(OpCodes.Bgt, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Ldfld, fCubeY)); il.Append(il.Create(OpCodes.Ldarg_2)); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Call, fnMathAbs)); il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Bgt, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube)); il.Append(il.Create(OpCodes.Ldfld, fCubeZ)); il.Append(il.Create(OpCodes.Ldarg_3)); il.Append(il.Create(OpCodes.Sub)); il.Append(il.Create(OpCodes.Call, fnMathAbs)); il.Append(il.Create(OpCodes.Ldc_I4_2)); il.Append(il.Create(OpCodes.Bgt, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Callvirt, mCubeRefr));

        il.Append(lblLoopNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblLoopChk);
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldfld, fClickableList)); il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Blt, lblLoopBody));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildGetHighlightMaterialMethod(
        TypeReference trMaterial, TypeReference trInt32, TypeDefinition cubeClickable,
        FieldDefinition fldHighlighter, FieldDefinition fldHighlightStyle,
        FieldDefinition fldMatGray, FieldDefinition fldMatCyan, FieldDefinition fldMatMagenta,
        FieldDefinition fldMatLime, FieldDefinition fldMatViolet,
        FieldDefinition fldMatCoral, FieldDefinition fldMatYellow, FieldDefinition fldMatBlue,
        MethodDefinition mBuilderGetInst, FieldDefinition fBaseMat, MethodDefinition mPickAdaptive,
        MethodReference fnObjBool, MethodReference fnMatCtor, MethodReference fnMatSetCol,
        MethodReference fnColorCtor4)
    {
        // public static Material PB_GetHighlightMaterial(Material fallback, CubeClickable cube)
        var m = new MethodDefinition(MethodGetHighMat, MethodAttributes.Public | MethodAttributes.Static, trMaterial);
        m.Parameters.Add(new ParameterDefinition("fallback", ParameterAttributes.None, trMaterial));
        m.Parameters.Add(new ParameterDefinition("cube", ParameterAttributes.None, cubeClickable));
        m.Body.InitLocals = true;
        var vBuilder = new VariableDefinition(mBuilderGetInst.ReturnType);
        var vMat     = new VariableDefinition(trMaterial);
        var vBest    = new VariableDefinition(trInt32);
        m.Body.Variables.Add(vBuilder);
        m.Body.Variables.Add(vMat);
        m.Body.Variables.Add(vBest);

        var il = m.Body.GetILProcessor();
        var lblFallback = il.Create(OpCodes.Ldarg_0);
        var lblStyle1   = il.Create(OpCodes.Ldsfld, fldHighlightStyle);
        var lblStyle2   = il.Create(OpCodes.Ldsfld, fldHighlightStyle);
        var lblStyle3   = il.Create(OpCodes.Ldsfld, fldHighlightStyle);
        var lblStyle4   = il.Create(OpCodes.Ldsfld, fldHighlightStyle);
        var lblStyle5   = il.Create(OpCodes.Ldsfld, fldHighlightStyle);

        // if (!PB_Highlighter || cube == null) return fallback;
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlighter));
        il.Append(il.Create(OpCodes.Brfalse, lblFallback));
        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Brfalse, lblFallback));

        // b = Builder.get_Inst(); if (!b || !b.baseMat) return fallback;
        il.Append(il.Create(OpCodes.Call, mBuilderGetInst));
        il.Append(il.Create(OpCodes.Stloc, vBuilder));
        il.Append(il.Create(OpCodes.Ldloc, vBuilder));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblFallback));
        il.Append(il.Create(OpCodes.Ldloc, vBuilder));
        il.Append(il.Create(OpCodes.Ldfld, fBaseMat));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblFallback));

        // Style 0: Grigio
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlightStyle));
        il.Append(il.Create(OpCodes.Brtrue, lblStyle1));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatGray, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 0.66f, 0.72f, 0.80f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatGray));
        il.Append(il.Create(OpCodes.Ret));

        // Style 1: Ciano Elettrico
        il.Append(lblStyle1);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Bne_Un, lblStyle2));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatCyan, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 0.12f, 0.90f, 0.98f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatCyan));
        il.Append(il.Create(OpCodes.Ret));

        // Style 2: Magenta Neon
        il.Append(lblStyle2);
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblStyle3));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatMagenta, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 1.00f, 0.18f, 0.96f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatMagenta));
        il.Append(il.Create(OpCodes.Ret));

        // Style 3: Lime Acido
        il.Append(lblStyle3);
        il.Append(il.Create(OpCodes.Ldc_I4_3));
        il.Append(il.Create(OpCodes.Bne_Un, lblStyle4));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatLime, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 0.61f, 1.00f, 0.10f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatLime));
        il.Append(il.Create(OpCodes.Ret));

        // Style 4: Viola UV
        il.Append(lblStyle4);
        il.Append(il.Create(OpCodes.Ldc_I4_4));
        il.Append(il.Create(OpCodes.Bne_Un, lblStyle5));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatViolet, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 0.65f, 0.30f, 1.00f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatViolet));
        il.Append(il.Create(OpCodes.Ret));

        // Style 5: Adattivo 3D in tempo reale (base Grigio; cambia colore solo se poco visibile contro i vicini colorati!)
        il.Append(lblStyle5);
        il.Append(il.Create(OpCodes.Ldc_I4_5));
        il.Append(il.Create(OpCodes.Bne_Un, lblFallback));

        il.Append(il.Create(OpCodes.Ldloc, vBuilder));
        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Call, mPickAdaptive));
        il.Append(il.Create(OpCodes.Stloc, vBest));

        // Se vBest < 0 -> grigio neutro base (PB_MatGray)
        var lblPickVivid = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vBest));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bge, lblPickVivid));
        EmitLazyColorMat(il, vBuilder, vMat, fldMatGray, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, 0.66f, 0.72f, 0.80f);
        il.Append(il.Create(OpCodes.Ldsfld, fldMatGray));
        il.Append(il.Create(OpCodes.Ret));
        il.Append(lblPickVivid);

        (FieldDefinition fld, float r, float g, float b)[] pool =
        {
            (fldMatCyan,    0.12f, 0.90f, 0.98f),
            (fldMatMagenta, 1.00f, 0.18f, 0.96f),
            (fldMatLime,    0.61f, 1.00f, 0.10f),
            (fldMatCoral,   1.00f, 0.16f, 0.18f),
            (fldMatYellow,  1.00f, 0.92f, 0.00f),
            (fldMatBlue,    0.20f, 0.42f, 1.00f)
        };

        for (int pi = 0; pi < pool.Length - 1; pi++)
        {
            var lblNextP = il.Create(OpCodes.Nop);
            il.Append(il.Create(OpCodes.Ldloc, vBest));
            il.Append(il.Create(OpCodes.Ldc_I4, pi));
            il.Append(il.Create(OpCodes.Bne_Un, lblNextP));
            EmitLazyColorMat(il, vBuilder, vMat, pool[pi].fld, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, pool[pi].r, pool[pi].g, pool[pi].b);
            il.Append(il.Create(OpCodes.Ldsfld, pool[pi].fld));
            il.Append(il.Create(OpCodes.Ret));
            il.Append(lblNextP);
        }
        var lastP = pool[pool.Length - 1];
        EmitLazyColorMat(il, vBuilder, vMat, lastP.fld, fBaseMat, fnObjBool, fnMatCtor, fnMatSetCol, fnColorCtor4, lastP.r, lastP.g, lastP.b);
        il.Append(il.Create(OpCodes.Ldsfld, lastP.fld));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblFallback);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static void EmitLazyColorMat(
        ILProcessor il, VariableDefinition vBuilder, VariableDefinition vMat,
        FieldDefinition targetField, FieldDefinition fBaseMat,
        MethodReference fnObjBool, MethodReference fnMatCtor,
        MethodReference fnMatSetCol, MethodReference fnColorCtor4,
        float r, float g, float b)
    {
        var lblExists = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldsfld, targetField));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brtrue, lblExists));

        il.Append(il.Create(OpCodes.Ldloc, vBuilder));
        il.Append(il.Create(OpCodes.Ldfld, fBaseMat));
        il.Append(il.Create(OpCodes.Newobj, fnMatCtor));
        il.Append(il.Create(OpCodes.Stloc, vMat));

        il.Append(il.Create(OpCodes.Ldloc, vMat));
        il.Append(il.Create(OpCodes.Ldc_R4, r));
        il.Append(il.Create(OpCodes.Ldc_R4, g));
        il.Append(il.Create(OpCodes.Ldc_R4, b));
        il.Append(il.Create(OpCodes.Ldc_R4, 1.0f));
        il.Append(il.Create(OpCodes.Newobj, fnColorCtor4));
        il.Append(il.Create(OpCodes.Callvirt, fnMatSetCol));

        il.Append(il.Create(OpCodes.Ldloc, vMat));
        il.Append(il.Create(OpCodes.Stsfld, targetField));

        il.Append(lblExists);
    }

    private static MethodDefinition BuildExportStateMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trString,
        TypeDefinition cubeClickable,
        FieldDefinition fXBounds, FieldDefinition fYBounds, FieldDefinition fZBounds,
        FieldDefinition fSelLayer, FieldDefinition fSelCol, FieldDefinition fCountsTotal,
        FieldDefinition fClickableList, FieldDefinition fCubeBurnt, FieldDefinition fCubeCol,
        MethodReference fnCubeListCount, MethodReference fnCubeListItem,
        MethodReference fnDataPath, MethodReference fnPathComb, MethodReference fnFileWrite,
        MethodReference fnIntToStr, MethodReference fnStrConcatA)
    {
        // Format: V3D,xBounds,yBounds,zBounds,selectedLayer,totalColors,remColors,selectedCol,layerRem,activeColRem
        var m = new MethodDefinition(MethodExportState, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vTotCols    = new VariableDefinition(trInt32);
        var vRemCols    = new VariableDefinition(trInt32);
        var vIdx        = new VariableDefinition(trInt32);
        var vLayerRem   = new VariableDefinition(trInt32);
        var vActiveRem  = new VariableDefinition(trInt32);
        var vCube       = new VariableDefinition(cubeClickable);
        var vTmpInt     = new VariableDefinition(trInt32);
        var vParts      = new VariableDefinition(new ArrayType(trString));
        m.Body.Variables.Add(vTotCols);
        m.Body.Variables.Add(vRemCols);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vLayerRem);
        m.Body.Variables.Add(vActiveRem);
        m.Body.Variables.Add(vCube);
        m.Body.Variables.Add(vTmpInt);
        m.Body.Variables.Add(vParts);

        var il = m.Body.GetILProcessor();
        var lblAfterCols = il.Create(OpCodes.Nop);
        var lblColCheck  = il.Create(OpCodes.Ldloc, vIdx);
        var lblColBody   = il.Create(OpCodes.Ldarg_0);
        var lblColNext   = il.Create(OpCodes.Ldloc, vIdx);

        // Count totalColors & remainingColors from colourCountsTotal
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vTotCols));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vRemCols));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fCountsTotal));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterCols));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fCountsTotal));
        il.Append(il.Create(OpCodes.Ldlen));
        il.Append(il.Create(OpCodes.Conv_I4));
        il.Append(il.Create(OpCodes.Stloc, vTotCols));

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblColCheck));

        il.Append(lblColBody);
        il.Append(il.Create(OpCodes.Ldfld, fCountsTotal));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Ldelem_I4));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblColNext));

        il.Append(il.Create(OpCodes.Ldloc, vRemCols));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vRemCols));

        il.Append(lblColNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblColCheck);
        il.Append(il.Create(OpCodes.Ldloc, vTotCols));
        il.Append(il.Create(OpCodes.Blt, lblColBody));

        il.Append(lblAfterCols);

        // Count layerRem and activeRem from clickableObjects
        var lblAfterCubes = il.Create(OpCodes.Nop);
        var lblCubeCheck  = il.Create(OpCodes.Ldloc, vIdx);
        var lblCubeBody   = il.Create(OpCodes.Ldarg_0);
        var lblCubeNext   = il.Create(OpCodes.Ldloc, vIdx);

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vLayerRem));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vActiveRem));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterCubes));

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblCubeCheck));

        il.Append(lblCubeBody);
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListItem));
        il.Append(il.Create(OpCodes.Stloc, vCube));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Brfalse, lblCubeNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeBurnt));
        il.Append(il.Create(OpCodes.Brtrue, lblCubeNext));

        il.Append(il.Create(OpCodes.Ldloc, vLayerRem));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vLayerRem));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Bne_Un, lblCubeNext));

        il.Append(il.Create(OpCodes.Ldloc, vActiveRem));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vActiveRem));

        il.Append(lblCubeNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblCubeCheck);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Blt, lblCubeBody));

        il.Append(lblAfterCubes);

        // Build string[18]: "V3D,", x, ",", y, ",", z, ",", selLayer, ",", totCols, ",", remCols, ",", selCol, ",", layerRem, ",", activeRem
        il.Append(il.Create(OpCodes.Ldc_I4, 18));
        il.Append(il.Create(OpCodes.Newarr, trString));
        il.Append(il.Create(OpCodes.Stloc, vParts));

        void SetLit(int idx, string s)
        {
            il.Append(il.Create(OpCodes.Ldloc, vParts));
            il.Append(il.Create(OpCodes.Ldc_I4, idx));
            il.Append(il.Create(OpCodes.Ldstr, s));
            il.Append(il.Create(OpCodes.Stelem_Ref));
        }

        void SetFieldInt(int idx, FieldDefinition fd)
        {
            il.Append(il.Create(OpCodes.Ldloc, vParts));
            il.Append(il.Create(OpCodes.Ldc_I4, idx));
            il.Append(il.Create(OpCodes.Ldarg_0));
            il.Append(il.Create(OpCodes.Ldfld, fd));
            il.Append(il.Create(OpCodes.Stloc, vTmpInt));
            il.Append(il.Create(OpCodes.Ldloca, vTmpInt));
            il.Append(il.Create(OpCodes.Call, fnIntToStr));
            il.Append(il.Create(OpCodes.Stelem_Ref));
        }

        void SetLocalInt(int idx, VariableDefinition vd)
        {
            il.Append(il.Create(OpCodes.Ldloc, vParts));
            il.Append(il.Create(OpCodes.Ldc_I4, idx));
            il.Append(il.Create(OpCodes.Ldloca, vd));
            il.Append(il.Create(OpCodes.Call, fnIntToStr));
            il.Append(il.Create(OpCodes.Stelem_Ref));
        }

        SetLit(0, "V3D,");
        SetFieldInt(1, fXBounds);
        SetLit(2, ",");
        SetFieldInt(3, fYBounds);
        SetLit(4, ",");
        SetFieldInt(5, fZBounds);
        SetLit(6, ",");
        SetFieldInt(7, fSelLayer);
        SetLit(8, ",");
        SetLocalInt(9, vTotCols);
        SetLit(10, ",");
        SetLocalInt(11, vRemCols);
        SetLit(12, ",");
        SetFieldInt(13, fSelCol);
        SetLit(14, ",");
        SetLocalInt(15, vLayerRem);
        SetLit(16, ",");
        SetLocalInt(17, vActiveRem);

        // File.WriteAllText(Path.Combine(Path.Combine(Application.dataPath, "Managed"), "pb_state.txt"), string.Concat(parts));
        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldstr, StateFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldloc, vParts));
        il.Append(il.Create(OpCodes.Call, fnStrConcatA));
        il.Append(il.Create(OpCodes.Call, fnFileWrite));
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildFocusMissingMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trVec3,
        TypeDefinition cubeClickable, TypeDefinition cameraMgr,
        FieldDefinition fldFocusIdx, FieldDefinition fClickableList, FieldDefinition fSelCol,
        FieldDefinition fCubeBurnt, FieldDefinition fCubeCol,
        MethodReference fnCubeListCount, MethodReference fnCubeListItem,
        MethodReference fnObjBool, MethodReference fnGetTrans, MethodReference fnGetPos,
        MethodDefinition mCamGetInst, FieldDefinition fCamTarget, FieldDefinition fCamScroll)
    {
        var m = new MethodDefinition(MethodFocusMissing, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vCount  = new VariableDefinition(trInt32);
        var vIdx    = new VariableDefinition(trInt32);
        var vStart  = new VariableDefinition(trInt32);
        var vRealI  = new VariableDefinition(trInt32);
        var vCube   = new VariableDefinition(cubeClickable);
        var vTarget = new VariableDefinition(cubeClickable);
        var vCam    = new VariableDefinition(cameraMgr);
        var vPos    = new VariableDefinition(trVec3);
        m.Body.Variables.Add(vCount);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vStart);
        m.Body.Variables.Add(vRealI);
        m.Body.Variables.Add(vCube);
        m.Body.Variables.Add(vTarget);
        m.Body.Variables.Add(vCam);
        m.Body.Variables.Add(vPos);

        var il = m.Body.GetILProcessor();
        var lblRet      = il.Create(OpCodes.Ret);
        var lblFound    = il.Create(OpCodes.Nop);
        var lblLoopChk  = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopBody = il.Create(OpCodes.Ldloc, vStart);
        var lblLoopNext = il.Create(OpCodes.Ldloc, vIdx);

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Stloc, vCount));

        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRet));

        // start = (PB_FocusIdx++) % count;
        il.Append(il.Create(OpCodes.Ldsfld, fldFocusIdx));
        il.Append(il.Create(OpCodes.Dup));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stsfld, fldFocusIdx));
        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Rem));
        il.Append(il.Create(OpCodes.Stloc, vStart));

        il.Append(il.Create(OpCodes.Ldnull));
        il.Append(il.Create(OpCodes.Stloc, vTarget));

        // Single pass cycling from vStart: prefer colIndex == selectedCol, fallback to first unburnt
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblLoopChk));

        il.Append(lblLoopBody);
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Rem));
        il.Append(il.Create(OpCodes.Stloc, vRealI));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Ldloc, vRealI));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListItem));
        il.Append(il.Create(OpCodes.Stloc, vCube));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Brfalse, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeBurnt));
        il.Append(il.Create(OpCodes.Brtrue, lblLoopNext));

        // Save first fallback if vTarget == null
        var lblCheckCol = il.Create(OpCodes.Ldloc, vCube);
        il.Append(il.Create(OpCodes.Ldloc, vTarget));
        il.Append(il.Create(OpCodes.Brtrue, lblCheckCol));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Stloc, vTarget));

        il.Append(lblCheckCol);
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Stloc, vTarget));
        il.Append(il.Create(OpCodes.Br, lblFound));

        il.Append(lblLoopNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblLoopChk);
        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Blt, lblLoopBody));

        il.Append(lblFound);
        il.Append(il.Create(OpCodes.Ldloc, vTarget));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Call, mCamGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCam));
        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        // cam.targetPos = target.transform.position;
        il.Append(il.Create(OpCodes.Ldloc, vTarget));
        il.Append(il.Create(OpCodes.Callvirt, fnGetTrans));
        il.Append(il.Create(OpCodes.Callvirt, fnGetPos));
        il.Append(il.Create(OpCodes.Stloc, vPos));

        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldloc, vPos));
        il.Append(il.Create(OpCodes.Stfld, fCamTarget));

        // if (cam.targetScrollDist < -22f) cam.targetScrollDist = -18f;
        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldfld, fCamScroll));
        il.Append(il.Create(OpCodes.Ldc_R4, -22.0f));
        il.Append(il.Create(OpCodes.Bge_Un, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldc_R4, -18.0f));
        il.Append(il.Create(OpCodes.Stfld, fCamScroll));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildApplyBrushMethod(
        TypeReference trVoid, TypeReference trInt32, TypeDefinition cubeClickable,
        FieldDefinition fldBrushRadius, FieldDefinition fAnimating, FieldDefinition fGameState,
        FieldDefinition fClickableList, FieldDefinition fSelCol,
        FieldDefinition fCubeX, FieldDefinition fCubeY, FieldDefinition fCubeZ,
        FieldDefinition fCubeCol, FieldDefinition fCubeBurnt,
        MethodReference fnCubeListCount, MethodReference fnCubeListItem,
        MethodReference fnMathAbs, MethodDefinition mBuilderSelect)
    {
        var m = new MethodDefinition(MethodApplyBrush, MethodAttributes.Public, trVoid);
        m.Parameters.Add(new ParameterDefinition("cx", ParameterAttributes.None, trInt32));
        m.Parameters.Add(new ParameterDefinition("cy", ParameterAttributes.None, trInt32));
        m.Parameters.Add(new ParameterDefinition("cz", ParameterAttributes.None, trInt32));
        m.Body.InitLocals = true;
        var vIdx  = new VariableDefinition(trInt32);
        var vCube = new VariableDefinition(cubeClickable);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vCube);

        var il = m.Body.GetILProcessor();
        var lblRet      = il.Create(OpCodes.Ret);
        var lblLoopChk  = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopBody = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopNext = il.Create(OpCodes.Ldloc, vIdx);

        // Guards: PB_BrushRadius > 0 && !animatingLayerAppearence && gameState == 2 && clickableObjects != null
        il.Append(il.Create(OpCodes.Ldsfld, fldBrushRadius));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fAnimating));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        // for (int i = clickableObjects.Count - 1; i >= 0; i--)
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblLoopChk));

        il.Append(lblLoopBody);
        // Bounds safety since SelectCube removes items from clickableObjects
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Bge, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListItem));
        il.Append(il.Create(OpCodes.Stloc, vCube));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Brfalse, lblLoopNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeBurnt));
        il.Append(il.Create(OpCodes.Brtrue, lblLoopNext));

        // Must match same layer Y & active selectedCol
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeY));
        il.Append(il.Create(OpCodes.Ldarg_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        // |c.x - cx| <= PB_BrushRadius && |c.z - cz| <= PB_BrushRadius
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeX));
        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Call, fnMathAbs));
        il.Append(il.Create(OpCodes.Ldsfld, fldBrushRadius));
        il.Append(il.Create(OpCodes.Bgt, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeZ));
        il.Append(il.Create(OpCodes.Ldarg_3));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Call, fnMathAbs));
        il.Append(il.Create(OpCodes.Ldsfld, fldBrushRadius));
        il.Append(il.Create(OpCodes.Bgt, lblLoopNext));

        // Color it!
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeX));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeY));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeZ));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Call, mBuilderSelect));

        // Stop if layer transitioned or game finished
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fAnimating));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblRet));

        il.Append(lblLoopNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblLoopChk);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bge, lblLoopBody));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildInEngineStepMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trString,
        TypeDefinition cubeClickable,
        FieldDefinition fldEngineMode, FieldDefinition fldEngineBudget,
        FieldDefinition fAnimating, FieldDefinition fGameState,
        FieldDefinition fClickableList, FieldDefinition fSelCol,
        FieldDefinition fCubeX, FieldDefinition fCubeY, FieldDefinition fCubeZ,
        FieldDefinition fCubeCol, FieldDefinition fCubeBurnt,
        MethodReference fnCubeListCount, MethodReference fnCubeListItem,
        MethodDefinition mBuilderSetCol, MethodDefinition mBuilderSelect,
        MethodReference fnDataPath, MethodReference fnPathComb,
        MethodReference fnFileExists, MethodReference fnFileDelete)
    {
        var m = new MethodDefinition(MethodInEngineStep, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vDone     = new VariableDefinition(trInt32);
        var vIdx      = new VariableDefinition(trInt32);
        var vCount    = new VariableDefinition(trInt32);
        var vCube     = new VariableDefinition(cubeClickable);
        var vChosen   = new VariableDefinition(cubeClickable);
        var vCmdPath  = new VariableDefinition(trString);
        m.Body.Variables.Add(vDone);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vCount);
        m.Body.Variables.Add(vCube);
        m.Body.Variables.Add(vChosen);
        m.Body.Variables.Add(vCmdPath);

        var il = m.Body.GetILProcessor();
        var lblRet        = il.Create(OpCodes.Ret);
        var lblClearCmd   = il.Create(OpCodes.Ldc_I4_0);
        var lblOuterCheck = il.Create(OpCodes.Ldloc, vDone);
        var lblOuterBody  = il.Create(OpCodes.Ldarg_0);

        // if (PB_EngineMode <= 0) return;
        il.Append(il.Create(OpCodes.Ldsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRet));

        // if (gameState == 3 /* Finished */) goto lblClearCmd;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_3));
        il.Append(il.Create(OpCodes.Beq, lblClearCmd));

        // if (gameState != 2 || animatingLayerAppearence || clickableObjects == null) return;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fAnimating));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        // vDone = 0; while (vDone < PB_EngineBudget)
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vDone));
        il.Append(il.Create(OpCodes.Br, lblOuterCheck));

        il.Append(lblOuterBody);
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListCount));
        il.Append(il.Create(OpCodes.Stloc, vCount));

        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRet));

        // Scan clickableObjects: prefer unburnt cube with colIndex == selectedCol; if mode==1 fallback to first unburnt
        var lblScanCheck = il.Create(OpCodes.Ldloc, vIdx);
        var lblScanBody  = il.Create(OpCodes.Ldarg_0);
        var lblScanNext  = il.Create(OpCodes.Ldloc, vIdx);
        var lblAfterScan = il.Create(OpCodes.Ldloc, vChosen);

        il.Append(il.Create(OpCodes.Ldnull));
        il.Append(il.Create(OpCodes.Stloc, vChosen));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblScanCheck));

        il.Append(lblScanBody);
        il.Append(il.Create(OpCodes.Ldfld, fClickableList));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnCubeListItem));
        il.Append(il.Create(OpCodes.Stloc, vCube));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Brfalse, lblScanNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeBurnt));
        il.Append(il.Create(OpCodes.Brtrue, lblScanNext));

        // If matches selectedCol -> pick immediately!
        var lblFallbackSave = il.Create(OpCodes.Ldsfld, fldEngineMode);
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Bne_Un, lblFallbackSave));

        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Stloc, vChosen));
        il.Append(il.Create(OpCodes.Br, lblAfterScan));

        // If mode == 1 and vChosen == null, save as fallback
        il.Append(lblFallbackSave);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Bne_Un, lblScanNext));
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Brtrue, lblScanNext));
        il.Append(il.Create(OpCodes.Ldloc, vCube));
        il.Append(il.Create(OpCodes.Stloc, vChosen));

        il.Append(lblScanNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblScanCheck);
        il.Append(il.Create(OpCodes.Ldloc, vCount));
        il.Append(il.Create(OpCodes.Blt, lblScanBody));

        // After scan: if vChosen == null -> if mode == 2 clear cmd, else wait
        il.Append(lblAfterScan);
        var lblHaveChosen = il.Create(OpCodes.Ldloc, vChosen);
        il.Append(il.Create(OpCodes.Brtrue, lblHaveChosen));

        il.Append(il.Create(OpCodes.Ldsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Beq, lblClearCmd));
        il.Append(il.Create(OpCodes.Ret));

        // If vChosen.colIndex != selectedCol -> SetCol(vChosen.colIndex)
        il.Append(lblHaveChosen);
        var lblDoSelect = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fSelCol));
        il.Append(il.Create(OpCodes.Beq, lblDoSelect));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Ldfld, fCubeCol));
        il.Append(il.Create(OpCodes.Call, mBuilderSetCol));

        // SelectCube(vChosen.x, vChosen.y, vChosen.z, vChosen)
        il.Append(lblDoSelect);
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Ldfld, fCubeX));
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Ldfld, fCubeY));
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Ldfld, fCubeZ));
        il.Append(il.Create(OpCodes.Ldloc, vChosen));
        il.Append(il.Create(OpCodes.Call, mBuilderSelect));

        // Check gameState == 3 -> clear cmd; animating or != 2 -> return
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_3));
        il.Append(il.Create(OpCodes.Beq, lblClearCmd));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fAnimating));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fGameState));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bne_Un, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vDone));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vDone));

        il.Append(lblOuterCheck);
        il.Append(il.Create(OpCodes.Ldsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Blt, lblOuterBody));
        il.Append(il.Create(OpCodes.Ret));

        // Clear engine command (finished!)
        il.Append(lblClearCmd);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));

        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldstr, EngineCmdFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vCmdPath));

        il.Append(il.Create(OpCodes.Ldloc, vCmdPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCmdPath));
        il.Append(il.Create(OpCodes.Call, fnFileDelete));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildSyncFlagsMethod(
        TypeReference trVoid, TypeReference trBool, TypeReference trInt32, TypeReference trString,
        TypeDefinition eventMgr,
        FieldDefinition fldNoErrors, FieldDefinition fldHighlighter, FieldDefinition fldTick,
        FieldDefinition fldEngineMode, FieldDefinition fldEngineBudget,
        FieldDefinition fldBrushRadius, FieldDefinition fldHighlightStyle, FieldDefinition fldLastSeasonal,
        MethodReference fnDataPath, MethodReference fnPathComb,
        MethodReference fnFileExists, MethodReference fnFileDelete,
        MethodReference fnFileRead, MethodReference fnStrTrim, MethodReference fnIntParse,
        MethodReference fnSetRunBg, MethodReference fnObjBool,
        MethodDefinition mBuilderRefresh, MethodDefinition mExportState, MethodDefinition mFocusMissing,
        MethodDefinition mReadSeasonal, MethodDefinition mEvtGetInst, MethodDefinition mEvtFind)
    {
        var m = new MethodDefinition(MethodSyncFlags, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vManaged   = new VariableDefinition(trString);
        var vPath      = new VariableDefinition(trString);
        var vSyncReq   = new VariableDefinition(trBool);
        var vOldHigh   = new VariableDefinition(trBool);
        var vOldStyle  = new VariableDefinition(trInt32);
        var vParsed    = new VariableDefinition(trInt32);
        var vSeasonal  = new VariableDefinition(trInt32);
        var vEvtMgr    = new VariableDefinition(eventMgr);
        m.Body.Variables.Add(vManaged);
        m.Body.Variables.Add(vPath);
        m.Body.Variables.Add(vSyncReq);
        m.Body.Variables.Add(vOldHigh);
        m.Body.Variables.Add(vOldStyle);
        m.Body.Variables.Add(vParsed);
        m.Body.Variables.Add(vSeasonal);
        m.Body.Variables.Add(vEvtMgr);

        var il = m.Body.GetILProcessor();
        var lblRet = il.Create(OpCodes.Ret);

        // PB_Tick++
        il.Append(il.Create(OpCodes.Ldsfld, fldTick));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stsfld, fldTick));

        // managed = Path.Combine(Application.dataPath, "Managed")
        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vManaged));

        // Always check focus request (responsive every frame!)
        var lblAfterFocus = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FocusReqFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterFocus));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileDelete));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, mFocusMissing));
        il.Append(lblAfterFocus);

        // Check sync_req
        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FlagFileSyncReq));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Stloc, vSyncReq));

        // Throttle full sync to every 10 frames unless syncReq
        var lblDoFull = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vSyncReq));
        il.Append(il.Create(OpCodes.Brtrue, lblDoFull));
        il.Append(il.Create(OpCodes.Ldsfld, fldTick));
        il.Append(il.Create(OpCodes.Ldc_I4, 10));
        il.Append(il.Create(OpCodes.Rem));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));

        il.Append(lblDoFull);
        // Delete sync_req if existed
        var lblAfterDelSync = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vSyncReq));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterDelSync));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileDelete));
        il.Append(lblAfterDelSync);

        // Save previous highlighter state
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlighter));
        il.Append(il.Create(OpCodes.Stloc, vOldHigh));
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlightStyle));
        il.Append(il.Create(OpCodes.Stloc, vOldStyle));

        // PB_NoErrors = File.Exists(pb_noerrors.flag)
        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FlagFileNoErrors));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Stsfld, fldNoErrors));

        // PB_Highlighter = File.Exists(pb_highlight.flag)
        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FlagFileHighlighter));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Stsfld, fldHighlighter));

        // PB_HighlightStyle from pb_highlight_style.cfg (0..5)
        EmitReadClampedIntCfg(il, vManaged, vPath, vParsed, HighlightStyleFileName, fldHighlightStyle, 0, 5,
            fnPathComb, fnFileExists, fnFileRead, fnStrTrim, fnIntParse);

        // PB_BrushRadius from pb_brush.cfg
        EmitReadClampedIntCfg(il, vManaged, vPath, vParsed, BrushCfgFileName, fldBrushRadius, 0, 2,
            fnPathComb, fnFileExists, fnFileRead, fnStrTrim, fnIntParse);

        // If Highlighter or Style changed -> RefreshCubes() live!
        var lblDoRefresh    = il.Create(OpCodes.Ldarg_0);
        var lblAfterRefresh = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlighter));
        il.Append(il.Create(OpCodes.Ldloc, vOldHigh));
        il.Append(il.Create(OpCodes.Bne_Un, lblDoRefresh));
        il.Append(il.Create(OpCodes.Ldsfld, fldHighlightStyle));
        il.Append(il.Create(OpCodes.Ldloc, vOldStyle));
        il.Append(il.Create(OpCodes.Beq, lblAfterRefresh));

        il.Append(lblDoRefresh);
        il.Append(il.Create(OpCodes.Call, mBuilderRefresh));
        il.Append(lblAfterRefresh);

        // Live Seasonal Event check! (offset +10: Auto=-1 -> 9; 0..6 -> 10..16)
        // Al primo avvio se è Auto (9) e PB_LastSeasonal era 0, memorizza 9 senza refresh ridondante.
        var lblAfterSeasonal = il.Create(OpCodes.Nop);
        var lblDoEvtRefresh  = il.Create(OpCodes.Ldloc, vSeasonal);
        il.Append(il.Create(OpCodes.Call, mReadSeasonal));
        il.Append(il.Create(OpCodes.Ldc_I4, 10));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vSeasonal));

        il.Append(il.Create(OpCodes.Ldloc, vSeasonal));
        il.Append(il.Create(OpCodes.Ldsfld, fldLastSeasonal));
        il.Append(il.Create(OpCodes.Beq, lblAfterSeasonal));

        // Se prima volta (PB_LastSeasonal == 0) e valore == 9 (Auto), salva e salta refresh
        il.Append(il.Create(OpCodes.Ldsfld, fldLastSeasonal));
        il.Append(il.Create(OpCodes.Brtrue, lblDoEvtRefresh));
        il.Append(il.Create(OpCodes.Ldloc, vSeasonal));
        il.Append(il.Create(OpCodes.Ldc_I4, 9));
        il.Append(il.Create(OpCodes.Bne_Un, lblDoEvtRefresh));
        il.Append(il.Create(OpCodes.Ldloc, vSeasonal));
        il.Append(il.Create(OpCodes.Stsfld, fldLastSeasonal));
        il.Append(il.Create(OpCodes.Br, lblAfterSeasonal));

        il.Append(lblDoEvtRefresh);
        il.Append(il.Create(OpCodes.Stsfld, fldLastSeasonal));

        il.Append(il.Create(OpCodes.Call, mEvtGetInst));
        il.Append(il.Create(OpCodes.Stloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Ldloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterSeasonal));

        il.Append(il.Create(OpCodes.Ldloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Callvirt, mEvtFind));
        il.Append(lblAfterSeasonal);

        // Engine command: pb_engine.cmd
        var lblEngOff   = il.Create(OpCodes.Ldc_I4_0);
        var lblEngMode1 = il.Create(OpCodes.Ldc_I4_1);
        var lblAfterEng = il.Create(OpCodes.Nop);

        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, EngineCmdFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblEngOff));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileRead));
        il.Append(il.Create(OpCodes.Callvirt, fnStrTrim));
        il.Append(il.Create(OpCodes.Ldloca, vParsed));
        il.Append(il.Create(OpCodes.Call, fnIntParse));
        il.Append(il.Create(OpCodes.Brfalse, lblEngOff));

        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblEngOff));

        // Application.runInBackground = true;
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Call, fnSetRunBg));

        // If parsed >= 1_000_000 -> mode = 2, budget = parsed - 1_000_000
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, 1_000_000));
        il.Append(il.Create(OpCodes.Blt, lblEngMode1));

        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, 1_000_000));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Br, lblAfterEng));

        il.Append(lblEngMode1);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Br, lblAfterEng));

        il.Append(lblEngOff);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineBudget));

        il.Append(lblAfterEng);

        // Export state to pb_state.txt
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, mExportState));

        il.Append(lblRet);
        return m;
    }

    private static void EmitReadClampedIntCfg(
        ILProcessor il, VariableDefinition vManaged, VariableDefinition vPath, VariableDefinition vParsed,
        string fileName, FieldDefinition targetField, int minVal, int maxVal,
        MethodReference fnPathComb, MethodReference fnFileExists, MethodReference fnFileRead,
        MethodReference fnStrTrim, MethodReference fnIntParse)
    {
        var lblZero = il.Create(OpCodes.Ldc_I4_0);
        var lblDone = il.Create(OpCodes.Nop);

        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, fileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblZero));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileRead));
        il.Append(il.Create(OpCodes.Callvirt, fnStrTrim));
        il.Append(il.Create(OpCodes.Ldloca, vParsed));
        il.Append(il.Create(OpCodes.Call, fnIntParse));
        il.Append(il.Create(OpCodes.Brfalse, lblZero));

        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, minVal));
        il.Append(il.Create(OpCodes.Blt, lblZero));

        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, maxVal));
        il.Append(il.Create(OpCodes.Bgt, lblZero));

        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Stsfld, targetField));
        il.Append(il.Create(OpCodes.Br, lblDone));

        il.Append(lblZero);
        il.Append(il.Create(OpCodes.Stsfld, targetField));
        il.Append(lblDone);
    }

    private static void PatchBuilderUpdate(MethodDefinition mUpdate, MethodDefinition mSyncFlags, MethodDefinition mInEngineStep)
    {
        var il = mUpdate.Body.GetILProcessor();
        var first = mUpdate.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, mSyncFlags));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, mInEngineStep));
    }

    private static void PatchBuilderSelectCube(
        MethodDefinition mSelect, FieldDefinition fldNoErrors, FieldDefinition fSelCol,
        MethodDefinition mRefreshAdapt)
    {
        // Trova: ldarg.0; ldfld Int16[,,] Builder::voxelProgress ... call Set(...)
        // Che arriva subito dopo `if (voxelProgress[x,y,z] == selectedCol) return;`
        var ins = mSelect.Body.Instructions;
        Instruction? target = null;
        for (int i = 2; i < ins.Count - 6; i++)
        {
            if (ins[i].OpCode == OpCodes.Ldarg_0 &&
                ins[i + 1].OpCode == OpCodes.Ldfld &&
                ins[i + 1].Operand is FieldReference fr &&
                fr.Name == "voxelProgress" &&
                ins[i - 1].OpCode == OpCodes.Ret)
            {
                target = ins[i];
                break;
            }
        }

        if (target == null)
            throw new InvalidOperationException("Punto di hook No-Errori in Builder::SelectCube non trovato.");

        // Preserva i branch target su `target` mutandola in-place!
        var il = mSelect.Body.GetILProcessor();
        var origLdarg0 = il.Create(OpCodes.Ldarg_0);

        target.OpCode = OpCodes.Ldsfld;
        target.Operand = fldNoErrors;

        var i1 = il.Create(OpCodes.Brfalse_S, origLdarg0);
        var i2 = il.Create(OpCodes.Ldarg_0);
        var i3 = il.Create(OpCodes.Ldfld, fSelCol);
        var i4 = il.Create(OpCodes.Ldloc_1);
        var i5 = il.Create(OpCodes.Beq_S, origLdarg0);
        var i6 = il.Create(OpCodes.Ret);

        il.InsertAfter(target, i1);
        il.InsertAfter(i1, i2);
        il.InsertAfter(i2, i3);
        il.InsertAfter(i3, i4);
        il.InsertAfter(i4, i5);
        il.InsertAfter(i5, i6);
        il.InsertAfter(i6, origLdarg0);

        // Refresh adattivo in tempo reale subito dopo CreateBasicVoxel(x, y, z)
        Instruction? callBasic = mSelect.Body.Instructions.FirstOrDefault(x =>
            (x.OpCode == OpCodes.Call || x.OpCode == OpCodes.Callvirt) &&
            x.Operand is MethodReference mr &&
            mr.Name == "CreateBasicVoxel");
        if (callBasic != null)
        {
            var r0 = il.Create(OpCodes.Ldarg_0);
            var r1 = il.Create(OpCodes.Ldarg_1);
            var r2 = il.Create(OpCodes.Ldarg_2);
            var r3 = il.Create(OpCodes.Ldarg_3);
            var r4 = il.Create(OpCodes.Call, mRefreshAdapt);
            il.InsertAfter(callBasic, r0);
            il.InsertAfter(r0, r1);
            il.InsertAfter(r1, r2);
            il.InsertAfter(r2, r3);
            il.InsertAfter(r3, r4);
        }
    }

    private static void PatchCubeClickableHolding(
        MethodDefinition mHold, MethodDefinition mBuilderGetInst,
        FieldDefinition fCubeX, FieldDefinition fCubeY, FieldDefinition fCubeZ,
        MethodDefinition mApplyBrush)
    {
        var ins = mHold.Body.Instructions;
        Instruction? callSelect = ins.FirstOrDefault(x =>
            (x.OpCode == OpCodes.Call || x.OpCode == OpCodes.Callvirt) &&
            x.Operand is MethodReference mr &&
            mr.Name == "SelectCube");

        if (callSelect == null)
            throw new InvalidOperationException("Chiamata Builder::SelectCube in CubeClickable::Holding non trovata.");

        var il = mHold.Body.GetILProcessor();
        var a = il.Create(OpCodes.Call, mBuilderGetInst);
        var b = il.Create(OpCodes.Ldarg_0);
        var c = il.Create(OpCodes.Ldfld, fCubeX);
        var d = il.Create(OpCodes.Ldarg_0);
        var e = il.Create(OpCodes.Ldfld, fCubeY);
        var f = il.Create(OpCodes.Ldarg_0);
        var g = il.Create(OpCodes.Ldfld, fCubeZ);
        var h = il.Create(OpCodes.Callvirt, mApplyBrush);

        il.InsertAfter(callSelect, a);
        il.InsertAfter(a, b);
        il.InsertAfter(b, c);
        il.InsertAfter(c, d);
        il.InsertAfter(d, e);
        il.InsertAfter(e, f);
        il.InsertAfter(f, g);
        il.InsertAfter(g, h);
    }

    private static void PatchCubeClickableRefreshGraphics(MethodDefinition mRefresh, MethodDefinition mGetHighMat)
    {
        // Trova il `callvirt Renderer::set_material(Material)` che segue immediatamente `ldfld matDefaultDark`
        var ins = mRefresh.Body.Instructions;
        Instruction? setMatCall = null;
        for (int i = 1; i < ins.Count; i++)
        {
            if (ins[i].OpCode == OpCodes.Callvirt &&
                ins[i].Operand is MethodReference mr &&
                mr.Name == "set_material" &&
                ins[i - 1].OpCode == OpCodes.Ldfld &&
                ins[i - 1].Operand is FieldReference fr &&
                fr.Name == "matDefaultDark")
            {
                setMatCall = ins[i];
                break;
            }
        }

        if (setMatCall == null)
            throw new InvalidOperationException("Punto di hook Evidenziatore in CubeClickable::RefreshGraphics non trovato.");

        // Preserva eventuali branch (es. `br.s setMatCall` da matDefault) mutando in-place!
        var origSetMatOperand = setMatCall.Operand;
        var il = mRefresh.Body.GetILProcessor();

        setMatCall.OpCode = OpCodes.Ldarg_0;
        setMatCall.Operand = null;

        var callGetMat = il.Create(OpCodes.Call, mGetHighMat);
        var callSetMat = il.Create(OpCodes.Callvirt, (MethodReference)origSetMatOperand);

        il.InsertAfter(setMatCall, callGetMat);
        il.InsertAfter(callGetMat, callSetMat);
    }

    private static bool HasAnyPixelBotHook(string dllPath)
    {
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? builder = asm.MainModule.GetType("Builder");
            return builder != null && builder.Fields.Any(f => f.Name.StartsWith("PB_", StringComparison.Ordinal));
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureInternalAccess(FieldDefinition field)
    {
        if (!field.IsPublic && !field.IsAssembly && !field.IsFamilyOrAssembly)
            field.IsAssembly = true;
    }

    private static void EnsureInternalAccess(MethodDefinition method)
    {
        if (!method.IsPublic && !method.IsAssembly && !method.IsFamilyOrAssembly)
            method.IsAssembly = true;
    }

    private static void EnsureInternalAccess(TypeDefinition type)
    {
        if (type.IsNestedPrivate)
            type.IsNestedAssembly = true;
    }

    private static void ExpandShortBranches(MethodBody body)
    {
        foreach (var ins in body.Instructions)
        {
            if (ins.OpCode == OpCodes.Br_S)           ins.OpCode = OpCodes.Br;
            else if (ins.OpCode == OpCodes.Brfalse_S) ins.OpCode = OpCodes.Brfalse;
            else if (ins.OpCode == OpCodes.Brtrue_S)  ins.OpCode = OpCodes.Brtrue;
            else if (ins.OpCode == OpCodes.Beq_S)     ins.OpCode = OpCodes.Beq;
            else if (ins.OpCode == OpCodes.Bge_S)     ins.OpCode = OpCodes.Bge;
            else if (ins.OpCode == OpCodes.Bgt_S)     ins.OpCode = OpCodes.Bgt;
            else if (ins.OpCode == OpCodes.Ble_S)     ins.OpCode = OpCodes.Ble;
            else if (ins.OpCode == OpCodes.Blt_S)     ins.OpCode = OpCodes.Blt;
            else if (ins.OpCode == OpCodes.Bne_Un_S)  ins.OpCode = OpCodes.Bne_Un;
            else if (ins.OpCode == OpCodes.Bge_Un_S)  ins.OpCode = OpCodes.Bge_Un;
            else if (ins.OpCode == OpCodes.Bgt_Un_S)  ins.OpCode = OpCodes.Bgt_Un;
            else if (ins.OpCode == OpCodes.Ble_Un_S)  ins.OpCode = OpCodes.Ble_Un;
            else if (ins.OpCode == OpCodes.Blt_Un_S)  ins.OpCode = OpCodes.Blt_Un;
            else if (ins.OpCode == OpCodes.Leave_S)   ins.OpCode = OpCodes.Leave;
        }
    }

    private static void PatchEventManagerFindCurrentEvent(MethodDefinition mFind, MethodDefinition mApplySeasonal)
    {
        var il = mFind.Body.GetILProcessor();
        var first = mFind.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, mApplySeasonal));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse, first));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
    }
}
