using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Patcher IL basato su Mono.Cecil dedicato a WooLoop (Unity Mono).
/// Hook PB_WooLoopHookV3 su RopeManager, MeshGenerator, MouseCursor, PinSpawner, InstructionSpawner,
/// CameraController, EventManager e SnowEffect:
/// - Motore In-Engine Animato Realistico a Mouse Libero:
///   * Calcola le tangenti esterne/incrociate esatte attorno a ogni piolo (R = 0.55f, passo 0.10f)
///     con sensi Clockwise/Anticlockwise, nodi a 360° su piolo iniziale/finale e wrap completi.
///   * Anima la coda tesa del filo + il cursore rocchetto in-game (MouseCursor::LateUpdate) facendoli
///     orbitare visibilmente attorno a ogni pallina mentre si annoda, senza mai spostare il mouse Windows.
///   * Aggiorna in tempo reale i colori dei pioli e le frecce istruzioni (PinSpawner + InstructionSpawner)
///     piolo dopo piolo, e chiude via CloseRope() senza alcun glitch di taglio (ReduceSize safe).
/// - Completa Filo Attivo (⚡ FILO) animato
/// - Telemetria live 100% automatica (PB_ExportState: fili rimanenti/totali, pioli, passi)
/// - No-Errori live (azzera failed/wrongPin + amplia tolleranza angolo sui pioli)
/// - Trova Piolo (◎ TROVA PIOLO): centra CameraController sul prossimo piolo bersaglio
/// - Eventi Stagionali & Anti-Neve live (EventManager::FindCurrentEvent + SnowEffect::Start)
/// </summary>
internal sealed class WooLoopIlPatcher
{
    private const string FieldNoErrors       = "PB_NoErrors";
    private const string FieldTick           = "PB_Tick";
    private const string FieldEngineMode     = "PB_EngineMode";
    private const string FieldEngineBudget   = "PB_EngineBudget";
    private const string FieldLastSeasonal   = "PB_LastSeasonal";
    private const string FieldPendingPoints  = "PB_PendingPoints";
    private const string FieldPendingSteps   = "PB_PendingSteps";
    private const string FieldPendingSpools  = "PB_PendingSpools";
    private const string FieldPendingIdx     = "PB_PendingIdx";
    private const string FieldPendingRoute   = "PB_PendingRoute";
    private const string FieldPauseFrames    = "PB_PauseFrames";
    private const string FieldTailCount      = "PB_TailCount";
    private const string FieldHasSpoolPos    = "PB_HasSpoolPos";
    private const string FieldActiveSpoolPos = "PB_ActiveSpoolPos";
    private const string FieldHookV5         = "PB_WooLoopHookV5";

    private const string MethodSyncFlags     = "PB_SyncFlags";
    private const string MethodExportState   = "PB_ExportState";
    private const string MethodInEngineStep  = "PB_InEngineStep";
    private const string MethodAppendPt      = "PB_AppendPoint";
    private const string MethodBuildPoints   = "PB_BuildRoutePoints";
    private const string MethodCloseAnim     = "PB_CloseAnimatedRoute";
    private const string MethodDriveCursor   = "PB_DriveVirtualCursor";
    private const string MethodFocusPin      = "PB_FocusNextPin";
    private const string MethodReadSeasonal  = "PB_ReadSeasonalOverride";
    private const string MethodApplySeasonal = "PB_ApplySeasonalOverride";

    private const string FlagFileNoErrors    = GameStateIpcBridge.FlagFileNoErrors;
    private const string FlagFileSyncReq     = GameStateIpcBridge.FlagFileSyncReq;
    private const string StateFileName       = GameStateIpcBridge.StateFileName;
    private const string EngineCmdFileName   = GameStateIpcBridge.EngineCmdFileName;
    private const string FocusReqFileName    = GameStateIpcBridge.FocusReqFileName;
    private const string SeasonalCfgFileName = GameStateIpcBridge.SeasonalCfgFileName;

    private readonly SteamGameLocator _locator;

    public WooLoopIlPatcher(SteamGameLocator locator)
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
            TypeDefinition? rm = asm.MainModule.GetType("RopeManager");
            if (rm == null)
                return false;

            return rm.Fields.Any(f => f.Name == FieldHookV5) &&
                   rm.Methods.Any(m => m.Name == MethodSyncFlags) &&
                   rm.Methods.Any(m => m.Name == MethodExportState) &&
                   rm.Methods.Any(m => m.Name == MethodInEngineStep) &&
                   rm.Methods.Any(m => m.Name == MethodAppendPt) &&
                   rm.Methods.Any(m => m.Name == MethodBuildPoints) &&
                   rm.Methods.Any(m => m.Name == MethodCloseAnim) &&
                   rm.Methods.Any(m => m.Name == MethodDriveCursor) &&
                   rm.Methods.Any(m => m.Name == MethodFocusPin) &&
                   rm.Methods.Any(m => m.Name == MethodReadSeasonal) &&
                   rm.Methods.Any(m => m.Name == MethodApplySeasonal);
        }
        catch
        {
            return false;
        }
    }

    public bool InstallOrUpgradeIlHook(string managedDir, out string errorMsg, bool checkGameRunning = true)
    {
        errorMsg = string.Empty;

        if (checkGameRunning && _locator.IsGameRunning(GameTarget.WooLoop))
        {
            errorMsg = "WooLoop è attualmente aperto.";
            return false;
        }

        string dllPath     = Path.Combine(managedDir, "Assembly-CSharp.dll");
        string cleanBackup = Path.Combine(managedDir, "Assembly-CSharp_PixelBot_Clean.dll");
        string tempPath    = Path.Combine(managedDir, "Assembly-CSharp_PATCHED.dll");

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
                TypeDefinition ropeMgr   = mod.GetType("RopeManager")        ?? throw new InvalidOperationException("RopeManager non trovato.");
                TypeDefinition meshGen   = mod.GetType("MeshGenerator")      ?? throw new InvalidOperationException("MeshGenerator non trovato.");
                TypeDefinition pinSpawn  = mod.GetType("PinSpawner")         ?? throw new InvalidOperationException("PinSpawner non trovato.");
                TypeDefinition instSpawn = mod.GetType("InstructionSpawner") ?? throw new InvalidOperationException("InstructionSpawner non trovato.");
                TypeDefinition clsType   = mod.GetType("CrossLevelStorage")  ?? throw new InvalidOperationException("CrossLevelStorage non trovato.");
                TypeDefinition lvlData   = mod.GetType("LevelData")          ?? throw new InvalidOperationException("LevelData non trovato.");
                TypeDefinition saveData  = mod.GetType("LevelSaveData")      ?? throw new InvalidOperationException("LevelSaveData non trovato.");
                TypeDefinition routeData = mod.GetType("RouteData")          ?? throw new InvalidOperationException("RouteData non trovato.");
                TypeDefinition routeInst = mod.GetType("RouteInstruction")   ?? throw new InvalidOperationException("RouteInstruction non trovato.");
                TypeDefinition pinData   = mod.GetType("PinData")            ?? throw new InvalidOperationException("PinData non trovato.");
                TypeDefinition ropePt    = mod.GetType("RopePoint")          ?? throw new InvalidOperationException("RopePoint non trovato.");
                TypeDefinition vec3Ser   = mod.GetType("Vector3Serializable") ?? throw new InvalidOperationException("Vector3Serializable non trovato.");
                TypeDefinition mouseCur  = mod.GetType("MouseCursor")        ?? throw new InvalidOperationException("MouseCursor non trovato.");
                TypeDefinition camCtrl   = mod.GetType("CameraController")   ?? throw new InvalidOperationException("CameraController non trovato.");
                TypeDefinition eventMgr  = mod.GetType("EventManager")       ?? throw new InvalidOperationException("EventManager non trovato.");
                TypeDefinition eventData = eventMgr.NestedTypes.FirstOrDefault(nt => nt.Name == "EventData")
                                           ?? throw new InvalidOperationException("EventManager/EventData non trovato.");
                TypeDefinition snowEff   = mod.GetType("SnowEffect")         ?? throw new InvalidOperationException("SnowEffect non trovato.");

                // Risolvi mscorlib v4.0 + UnityEngine.CoreModule nativi
                AssemblyNameReference mscorlibRef  = mod.AssemblyReferences.First(r => r.Name == "mscorlib");
                AssemblyDefinition mscorlibAsm     = resolver.Resolve(mscorlibRef);
                AssemblyNameReference unityCoreRef = mod.AssemblyReferences.First(r => r.Name == "UnityEngine.CoreModule");
                AssemblyDefinition unityCoreAsm    = resolver.Resolve(unityCoreRef);

                TypeDefinition tdFile   = mscorlibAsm.MainModule.GetType("System.IO.File");
                TypeDefinition tdPath   = mscorlibAsm.MainModule.GetType("System.IO.Path");
                TypeDefinition tdInt32  = mscorlibAsm.MainModule.GetType("System.Int32");
                TypeDefinition tdString = mscorlibAsm.MainModule.GetType("System.String");

                TypeDefinition tdApp   = unityCoreAsm.MainModule.GetType("UnityEngine.Application");
                TypeDefinition tdObj   = unityCoreAsm.MainModule.GetType("UnityEngine.Object");
                TypeDefinition tdComp  = unityCoreAsm.MainModule.GetType("UnityEngine.Component");
                TypeDefinition tdTrans = unityCoreAsm.MainModule.GetType("UnityEngine.Transform");
                TypeDefinition tdVec2  = unityCoreAsm.MainModule.GetType("UnityEngine.Vector2");
                TypeDefinition tdVec3  = unityCoreAsm.MainModule.GetType("UnityEngine.Vector3");
                TypeDefinition tdMathf = unityCoreAsm.MainModule.GetType("UnityEngine.Mathf");

                TypeReference trBool   = mod.TypeSystem.Boolean;
                TypeReference trInt16  = mod.TypeSystem.Int16;
                TypeReference trInt32  = mod.TypeSystem.Int32;
                TypeReference trSingle = mod.TypeSystem.Single;
                TypeReference trString = mod.TypeSystem.String;
                TypeReference trVoid   = mod.TypeSystem.Void;
                TypeReference trVec3   = mod.ImportReference(tdVec3);

                MethodReference fnFileExists = mod.ImportReference(tdFile.Methods.First(m => m.Name == "Exists" && m.Parameters.Count == 1));
                MethodReference fnFileDelete = mod.ImportReference(tdFile.Methods.First(m => m.Name == "Delete" && m.Parameters.Count == 1));
                MethodReference fnFileRead   = mod.ImportReference(tdFile.Methods.First(m => m.Name == "ReadAllText" && m.Parameters.Count == 1));
                MethodReference fnFileWrite  = mod.ImportReference(tdFile.Methods.First(m => m.Name == "WriteAllText" && m.Parameters.Count == 2));
                MethodReference fnPathComb   = mod.ImportReference(tdPath.Methods.First(m => m.Name == "Combine" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.Name == "String"));
                MethodReference fnIntParse   = mod.ImportReference(tdInt32.Methods.First(m => m.Name == "TryParse" && m.Parameters.Count == 2));
                MethodReference fnIntToStr   = mod.ImportReference(tdInt32.Methods.First(m => m.Name == "ToString" && m.Parameters.Count == 0));
                MethodReference fnStrTrim    = mod.ImportReference(tdString.Methods.First(m => m.Name == "Trim" && m.Parameters.Count == 0));
                MethodReference fnStrConcatA = mod.ImportReference(tdString.Methods.First(m => m.Name == "Concat" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.String[]"));

                MethodReference fnDataPath   = mod.ImportReference(tdApp.Methods.First(m => m.Name == "get_dataPath"));
                MethodReference fnSetRunBg   = mod.ImportReference(tdApp.Methods.First(m => m.Name == "set_runInBackground"));
                MethodReference fnObjBool    = mod.ImportReference(tdObj.Methods.First(m => m.Name == "op_Implicit" && m.Parameters.Count == 1));
                MethodReference fnObjDestroy = mod.ImportReference(tdObj.Methods.First(m => m.Name == "Destroy" && m.Parameters.Count == 1));
                MethodReference fnGetTrans   = mod.ImportReference(tdComp.Methods.First(m => m.Name == "get_transform"));
                MethodReference fnGetGo      = mod.ImportReference(tdComp.Methods.First(m => m.Name == "get_gameObject"));
                MethodReference fnSetPos     = mod.ImportReference(tdTrans.Methods.First(m => m.Name == "set_position"));
                MethodReference fnVec3Ctor3  = mod.ImportReference(tdVec3.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 3));
                FieldReference fVec2X        = mod.ImportReference(tdVec2.Fields.First(f => f.Name == "x"));
                FieldReference fVec2Y        = mod.ImportReference(tdVec2.Fields.First(f => f.Name == "y"));
                FieldReference fVec3X        = mod.ImportReference(tdVec3.Fields.First(f => f.Name == "x"));
                FieldReference fVec3Y        = mod.ImportReference(tdVec3.Fields.First(f => f.Name == "y"));

                MethodReference fnMathAtan2  = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Atan2" && m.Parameters.Count == 2));
                MethodReference fnMathCos    = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Cos" && m.Parameters.Count == 1));
                MethodReference fnMathSin    = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Sin" && m.Parameters.Count == 1));
                MethodReference fnMathAcos   = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Acos" && m.Parameters.Count == 1));
                MethodReference fnMathSqrt   = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Sqrt" && m.Parameters.Count == 1));
                MethodReference fnMathCeil   = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "CeilToInt" && m.Parameters.Count == 1));
                MethodReference fnMathClamp  = mod.ImportReference(tdMathf.Methods.First(m => m.Name == "Clamp" && m.Parameters.Count == 3 && m.Parameters[0].ParameterType.FullName == "System.Single"));

                // Riferimenti nativi RopeManager & classi WooLoop
                FieldDefinition fRmSelectedRoute   = ropeMgr.Fields.First(f => f.Name == "selectedRoute");
                FieldDefinition fRmCurrInst        = ropeMgr.Fields.First(f => f.Name == "currentRouteInstruction");
                FieldDefinition fRmRope            = ropeMgr.Fields.First(f => f.Name == "rope");
                FieldDefinition fRmStaticIdx       = ropeMgr.Fields.First(f => f.Name == "currentStaticIndex");
                FieldDefinition fRmLastStaticIdx   = ropeMgr.Fields.First(f => f.Name == "lastStaticPointIndex");
                FieldDefinition fRmMainMeshGen     = ropeMgr.Fields.First(f => f.Name == "mainMeshGenerator");
                FieldDefinition fRmMeshGens        = ropeMgr.Fields.First(f => f.Name == "meshGenerators");
                FieldDefinition fRmHasTouchedPin   = ropeMgr.Fields.First(f => f.Name == "hasTouchedAPin");
                FieldDefinition fRmFailed          = ropeMgr.Fields.First(f => f.Name == "failed");
                FieldDefinition fRmWrongPin        = ropeMgr.Fields.First(f => f.Name == "currentlyTouchingWrongPin");
                FieldDefinition fRmStartPin        = ropeMgr.Fields.First(f => f.Name == "currentlyTouchingStartingPin");
                FieldDefinition fRmCorrectPin      = ropeMgr.Fields.First(f => f.Name == "currentlyTouchingCorrectPin");
                FieldDefinition fRmIgnoreMouse     = ropeMgr.Fields.First(f => f.Name == "ignoreMouseInput");
                FieldDefinition fRmGiveAngle       = ropeMgr.Fields.First(f => f.Name == "instructionCompleteGiveAngle");
                MethodDefinition mRmUpdate         = ropeMgr.Methods.First(m => m.Name == "Update" && m.Parameters.Count == 0);
                MethodDefinition mRmCloseRope      = ropeMgr.Methods.First(m => m.Name == "CloseRope" && m.Parameters.Count == 0);
                MethodDefinition mRmCycleRoute     = ropeMgr.Methods.First(m => m.Name == "CycleSelectedRoute" && m.Parameters.Count == 2);
                MethodDefinition mRmRefreshAll     = ropeMgr.Methods.First(m => m.Name == "RefreshAllGraphics" && m.Parameters.Count == 1);
                MethodDefinition mRmRefreshRope    = ropeMgr.Methods.First(m => m.Name == "RefreshRope" && m.Parameters.Count == 0);
                MethodDefinition mRmManageDyn      = ropeMgr.Methods.First(m => m.Name == "ManageDynamicRopeGenerators" && m.Parameters.Count == 0);
                MethodDefinition mRmGetVisZ        = ropeMgr.Methods.First(m => m.Name == "GetVisualZPos" && m.Parameters.Count == 2);

                FieldDefinition fMgStartIdx        = meshGen.Fields.First(f => f.Name == "startIndex");
                FieldDefinition fMgEndIdx          = meshGen.Fields.First(f => f.Name == "endIndex");
                FieldDefinition fMgRopeId          = meshGen.Fields.First(f => f.Name == "ropeId");

                MethodDefinition mPinSpGetInst     = pinSpawn.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mPinSpRefresh     = pinSpawn.Methods.First(m => m.Name == "RefreshPinColours");
                MethodDefinition mInstSpGetInst    = instSpawn.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mInstSpRefresh    = instSpawn.Methods.First(m => m.Name == "RefreshInstructions");

                MethodDefinition mClsGetInst       = clsType.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mClsCheckGameOver = clsType.Methods.First(m => m.Name == "CheckGameOver" && m.Parameters.Count == 1);
                FieldDefinition fClsLevelData      = clsType.Fields.First(f => f.Name == "levelData");
                FieldDefinition fClsSaveData       = clsType.Fields.First(f => f.Name == "levelSaveData");
                FieldDefinition fClsGameOver       = clsType.Fields.First(f => f.Name == "gameOver");

                FieldDefinition fLvlPins           = lvlData.Fields.First(f => f.Name == "pins");
                FieldDefinition fLvlRoutes         = lvlData.Fields.First(f => f.Name == "routes");
                FieldDefinition fLvlOffset         = lvlData.Fields.First(f => f.Name == "offset");
                FieldDefinition fSaveRoutesDone    = saveData.Fields.First(f => f.Name == "levelRoutesCompleted");

                FieldDefinition fRouteInsts        = routeData.Fields.First(f => f.Name == "instructions");
                FieldDefinition fInstPinIdx        = routeInst.Fields.First(f => f.Name == "pinIndex");
                FieldDefinition fInstRotation      = routeInst.Fields.First(f => f.Name == "rotation");
                FieldDefinition fInstWrap          = routeInst.Fields.First(f => f.Name == "wrap");
                FieldDefinition fPinPos            = pinData.Fields.First(f => f.Name == "position");

                FieldDefinition fRpStuck           = ropePt.Fields.First(f => f.Name == "stuck");
                FieldDefinition fRpPos             = ropePt.Fields.First(f => f.Name == "pos");
                FieldDefinition fRpVisPos          = ropePt.Fields.First(f => f.Name == "visualPos");
                FieldDefinition fRpPin             = ropePt.Fields.First(f => f.Name == "pin");
                MethodDefinition mVec3ToSer        = vec3Ser.Methods.First(m => m.Name == "op_Implicit" && m.ReturnType.Name == "Vector3Serializable");
                MethodDefinition mSerToVec3        = vec3Ser.Methods.First(m => m.Name == "op_Implicit" && m.ReturnType.Name == "Vector3");

                MethodDefinition mMcGetInst        = mouseCur.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mMcSetLifted      = mouseCur.Methods.First(m => m.Name == "SetMouseAsLifted");
                MethodDefinition mMcSetCursorPos   = mouseCur.Methods.First(m => m.Name == "SetCursorPos" && m.Parameters.Count == 1);
                MethodDefinition mMcUpdateIcon     = mouseCur.Methods.First(m => m.Name == "UpdateIcon" && m.Parameters.Count == 0);
                MethodDefinition mMcLateUpdate     = mouseCur.Methods.First(m => m.Name == "LateUpdate" && m.Parameters.Count == 0);
                FieldDefinition fMcPressed         = mouseCur.Fields.First(f => f.Name == "pressed");

                MethodDefinition mCamGetInst       = camCtrl.Methods.First(m => m.Name == "get_Inst");
                FieldDefinition fCamTargetPos      = camCtrl.Fields.First(f => f.Name == "targetPos");
                FieldDefinition fCamTargetSize     = camCtrl.Fields.First(f => f.Name == "targetCamSize");
                FieldDefinition fCamZoomedOut      = camCtrl.Fields.First(f => f.Name == "zoomedOut");

                MethodDefinition mEvtGetInst       = eventMgr.Methods.First(m => m.Name == "get_Inst");
                MethodDefinition mEvtFind          = eventMgr.Methods.First(m => m.Name == "FindCurrentEvent");
                FieldDefinition fEvtEvents         = eventMgr.Fields.First(f => f.Name == "events");
                FieldDefinition fEvtCurrent        = eventMgr.Fields.First(f => f.Name == "currentEvent");
                FieldDefinition fEvtInit           = eventMgr.Fields.First(f => f.Name == "initialised");
                FieldDefinition fEvtPartSys        = eventMgr.Fields.First(f => f.Name == "particleSys");
                FieldDefinition fEvtDataName       = eventData.Fields.First(f => f.Name == "eventName");

                MethodDefinition mSnowStart        = snowEff.Methods.First(m => m.Name == "Start");

                // Promuovi a internal (Assembly) tutti i membri privati cross-class (zero impatto serializzazione Unity!)
                EnsureInternalAccess(eventData);
                EnsureInternalAccess(fMgStartIdx);
                EnsureInternalAccess(fMgEndIdx);
                EnsureInternalAccess(fMgRopeId);
                EnsureInternalAccess(mPinSpGetInst);
                EnsureInternalAccess(mPinSpRefresh);
                EnsureInternalAccess(mInstSpGetInst);
                EnsureInternalAccess(mInstSpRefresh);
                EnsureInternalAccess(fMcPressed);
                EnsureInternalAccess(mMcSetCursorPos);
                EnsureInternalAccess(mMcUpdateIcon);
                EnsureInternalAccess(mMcGetInst);
                EnsureInternalAccess(mMcSetLifted);
                EnsureInternalAccess(fCamTargetPos);
                EnsureInternalAccess(fCamTargetSize);
                EnsureInternalAccess(fCamZoomedOut);
                EnsureInternalAccess(fEvtPartSys);
                EnsureInternalAccess(fEvtEvents);
                EnsureInternalAccess(fEvtCurrent);
                EnsureInternalAccess(fEvtInit);
                EnsureInternalAccess(fEvtDataName);
                EnsureInternalAccess(mEvtGetInst);
                EnsureInternalAccess(mEvtFind);
                EnsureInternalAccess(mCamGetInst);
                EnsureInternalAccess(mClsGetInst);
                EnsureInternalAccess(mClsCheckGameOver);
                EnsureInternalAccess(fLvlOffset);

                // Riferimenti generici List<T>
                var listRopePtType = (GenericInstanceType)fRmRope.FieldType;
                TypeDefinition tdListGeneric = listRopePtType.ElementType.Resolve();
                TypeReference trListGeneric  = mod.ImportReference(tdListGeneric);

                MethodReference fnRopeCtor   = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 0));
                MethodReference fnRopeClear  = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "Clear"));
                MethodReference fnRopeAdd    = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "Add"));
                MethodReference fnRopeCount   = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnRopeItem    = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));
                MethodReference fnRopeSetItem = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "set_Item"));
                MethodReference fnRopeRemRng  = MakeGenericMethodRef(mod, listRopePtType, tdListGeneric.Methods.First(m => m.Name == "RemoveRange" && m.Parameters.Count == 2));

                var listMgType = (GenericInstanceType)fRmMeshGens.FieldType;
                MethodReference fnMgListCount = MakeGenericMethodRef(mod, listMgType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnMgListItem  = MakeGenericMethodRef(mod, listMgType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));
                MethodReference fnMgListRemAt = MakeGenericMethodRef(mod, listMgType, tdListGeneric.Methods.First(m => m.Name == "RemoveAt"));

                var listIntType = new GenericInstanceType(trListGeneric);
                listIntType.GenericArguments.Add(trInt32);
                MethodReference fnIntListCtor = MakeGenericMethodRef(mod, listIntType, tdListGeneric.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 0));
                MethodReference fnIntListAdd  = MakeGenericMethodRef(mod, listIntType, tdListGeneric.Methods.First(m => m.Name == "Add"));
                MethodReference fnIntListItem = MakeGenericMethodRef(mod, listIntType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                var listVec3Type = new GenericInstanceType(trListGeneric);
                listVec3Type.GenericArguments.Add(trVec3);
                MethodReference fnVecListCtor = MakeGenericMethodRef(mod, listVec3Type, tdListGeneric.Methods.First(m => m.Name == ".ctor" && m.Parameters.Count == 0));
                MethodReference fnVecListAdd  = MakeGenericMethodRef(mod, listVec3Type, tdListGeneric.Methods.First(m => m.Name == "Add"));
                MethodReference fnVecListItem = MakeGenericMethodRef(mod, listVec3Type, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                var listRouteType = (GenericInstanceType)fLvlRoutes.FieldType;
                MethodReference fnRouteListCount = MakeGenericMethodRef(mod, listRouteType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnRouteListItem  = MakeGenericMethodRef(mod, listRouteType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                var listPinType = (GenericInstanceType)fLvlPins.FieldType;
                MethodReference fnPinListCount = MakeGenericMethodRef(mod, listPinType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnPinListItem  = MakeGenericMethodRef(mod, listPinType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                var listInstType = (GenericInstanceType)fRouteInsts.FieldType;
                MethodReference fnInstListCount = MakeGenericMethodRef(mod, listInstType, tdListGeneric.Methods.First(m => m.Name == "get_Count"));
                MethodReference fnInstListItem  = MakeGenericMethodRef(mod, listInstType, tdListGeneric.Methods.First(m => m.Name == "get_Item"));

                // Campi statici su RopeManager
                FieldDefinition AddStaticField(string name, TypeReference type)
                {
                    var f = new FieldDefinition(name, FieldAttributes.Public | FieldAttributes.Static, type);
                    ropeMgr.Fields.Add(f);
                    return f;
                }

                FieldDefinition fldNoErrors       = AddStaticField(FieldNoErrors, trBool);
                FieldDefinition fldTick           = AddStaticField(FieldTick, trInt32);
                FieldDefinition fldEngineMode     = AddStaticField(FieldEngineMode, trInt32);
                FieldDefinition fldEngineBudget   = AddStaticField(FieldEngineBudget, trInt32);
                FieldDefinition fldLastSeasonal   = AddStaticField(FieldLastSeasonal, trInt32);
                FieldDefinition fldPendingPoints  = AddStaticField(FieldPendingPoints, listRopePtType);
                FieldDefinition fldPendingSteps   = AddStaticField(FieldPendingSteps, listIntType);
                FieldDefinition fldPendingSpools  = AddStaticField(FieldPendingSpools, listVec3Type);
                FieldDefinition fldPendingIdx     = AddStaticField(FieldPendingIdx, trInt32);
                FieldDefinition fldPendingRoute   = AddStaticField(FieldPendingRoute, trInt32);
                FieldDefinition fldPauseFrames    = AddStaticField(FieldPauseFrames, trInt32);
                FieldDefinition fldTailCount      = AddStaticField(FieldTailCount, trInt32);
                FieldDefinition fldHasSpoolPos    = AddStaticField(FieldHasSpoolPos, trBool);
                FieldDefinition fldActiveSpoolPos = AddStaticField(FieldActiveSpoolPos, trVec3);
                AddStaticField(FieldHookV5, trInt32);

                // ── 1. PB_ReadSeasonalOverride() : int ────────────────────────
                var mReadSeasonal = BuildReadSeasonalMethod(
                    trInt32, trString, fnDataPath, fnPathComb, fnFileExists, fnFileRead, fnStrTrim, fnIntParse);
                ropeMgr.Methods.Add(mReadSeasonal);

                // ── 2. PB_ApplySeasonalOverride(EventManager) : bool ──────────
                var mApplySeasonal = BuildApplySeasonalMethod(
                    trBool, trInt32, eventMgr, eventData,
                    mReadSeasonal, fEvtEvents, fEvtCurrent, fEvtInit, fEvtPartSys, fEvtDataName, fnObjBool, fnObjDestroy);
                ropeMgr.Methods.Add(mApplySeasonal);

                // ── 3. PB_ExportState() : void ────────────────────────────────
                var mExportState = BuildExportStateMethod(
                    trVoid, trInt32, trString, clsType, lvlData, routeData,
                    mClsGetInst, fClsLevelData, fClsSaveData, fClsGameOver,
                    fLvlPins, fLvlRoutes, fSaveRoutesDone, fRouteInsts,
                    fRmSelectedRoute, fRmCurrInst,
                    fnObjBool, fnPinListCount, fnRouteListCount, fnRouteListItem, fnInstListCount,
                    fnDataPath, fnPathComb, fnFileWrite, fnIntToStr, fnStrConcatA);
                ropeMgr.Methods.Add(mExportState);

                // ── 4. PB_FocusNextPin() : void ───────────────────────────────
                var mFocusPin = BuildFocusPinMethod(
                    trVoid, trInt32, trVec3, clsType, lvlData, routeData, routeInst, pinData, camCtrl,
                    mClsGetInst, fClsLevelData, fLvlRoutes, fLvlPins, fLvlOffset, fRouteInsts, fInstPinIdx, fPinPos,
                    fRmSelectedRoute, fRmCurrInst,
                    fnObjBool, fnRouteListCount, fnRouteListItem, fnInstListCount, fnInstListItem, fnPinListCount, fnPinListItem,
                    mCamGetInst, fCamTargetPos, fCamTargetSize, fCamZoomedOut, fVec2X, fVec2Y, fVec3X, fVec3Y, fnVec3Ctor3);
                ropeMgr.Methods.Add(mFocusPin);

                // ── 5. PB_AppendPoint(x, y, pinId, stepIdx, spoolX, spoolY) ───
                var mAppendPt = BuildAppendPointMethod(
                    trVoid, trSingle, trInt16, trInt32, trVec3, ropePt,
                    fldPendingPoints, fldPendingSteps, fldPendingSpools,
                    fnVec3Ctor3, mRmGetVisZ, fnRopeCount, fnRopeAdd, fnIntListAdd, fnVecListAdd,
                    fRpStuck, fRpPos, fRpVisPos, fRpPin, mVec3ToSer);
                ropeMgr.Methods.Add(mAppendPt);

                // ── 6. PB_BuildRoutePoints(int routeIdx) : bool ───────────────
                var mBuildPoints = BuildRoutePointsMethod(
                    trBool, trInt16, trInt32, trSingle, trVec3,
                    clsType, lvlData, routeData, routeInst, pinData,
                    fldPendingPoints, fldPendingSteps, fldPendingSpools,
                    mClsGetInst, fClsLevelData, fLvlRoutes, fLvlPins, fLvlOffset, fRouteInsts,
                    fInstPinIdx, fInstRotation, fInstWrap, fPinPos,
                    fnObjBool, fnRopeCtor, fnIntListCtor, fnVecListCtor, fnRopeCount,
                    fnRouteListCount, fnRouteListItem, fnInstListCount, fnInstListItem, fnPinListCount, fnPinListItem,
                    fVec2X, fVec2Y, fVec3X, fVec3Y, fnMathAtan2, fnMathCos, fnMathSin, fnMathAcos, fnMathSqrt, fnMathCeil, fnMathClamp,
                    mAppendPt);
                ropeMgr.Methods.Add(mBuildPoints);

                // ── 7. PB_CloseAnimatedRoute() : bool ─────────────────────────
                var mCloseAnim = BuildCloseAnimatedRouteMethod(
                    trBool, trInt32, clsType, mouseCur,
                    fldPendingPoints, fldPendingSteps, fldPendingSpools, fldPendingIdx, fldPendingRoute,
                    fldPauseFrames, fldTailCount, fldHasSpoolPos,
                    mClsGetInst, mClsCheckGameOver, fClsSaveData, fSaveRoutesDone,
                    fRmSelectedRoute, fRmCurrInst, fRmRope, fRmHasTouchedPin,
                    fRmStartPin, fRmCorrectPin, fRmIgnoreMouse,
                    mRmCloseRope, mRmCycleRoute, mRmRefreshAll,
                    mMcGetInst, mMcSetLifted,
                    fnObjBool, fnRopeClear, fnRopeAdd, fnRopeCount, fnRopeItem, fnRopeSetItem);
                ropeMgr.Methods.Add(mCloseAnim);

                // ── 8. PB_DriveVirtualCursor(MouseCursor) : bool ──────────────
                var mDriveCursor = BuildDriveVirtualCursorMethod(
                    trBool, mouseCur, fldEngineMode, fldHasSpoolPos, fldActiveSpoolPos,
                    fnGetTrans, fnSetPos, mMcSetCursorPos, fMcPressed, mMcUpdateIcon);
                ropeMgr.Methods.Add(mDriveCursor);

                // ── 9. PB_InEngineStep() : void ───────────────────────────────
                var mInEngineStep = BuildInEngineStepMethod(
                    trVoid, trInt32, trSingle, trVec3, trString,
                    clsType, pinSpawn, instSpawn, meshGen, ropePt,
                    fldEngineMode, fldEngineBudget, fldPendingPoints, fldPendingSteps, fldPendingSpools,
                    fldPendingIdx, fldPendingRoute, fldPauseFrames, fldTailCount, fldHasSpoolPos, fldActiveSpoolPos,
                    mClsGetInst, fClsGameOver,
                    fRmSelectedRoute, fRmCurrInst, fRmRope, fRmStaticIdx, fRmLastStaticIdx,
                    fRmMainMeshGen, fRmMeshGens, fRmHasTouchedPin, fRmFailed, fRmWrongPin,
                    fMgStartIdx, fMgEndIdx, fMgRopeId, fRpStuck, fRpPos, fRpVisPos, fRpPin,
                    mRmRefreshRope, mRmRefreshAll, mRmManageDyn, mRmGetVisZ, mBuildPoints, mCloseAnim,
                    mPinSpGetInst, mPinSpRefresh, mInstSpGetInst, mInstSpRefresh,
                    mSerToVec3, mVec3ToSer, fVec3X, fVec3Y, fnVec3Ctor3,
                    fnObjBool, fnObjDestroy, fnGetGo, fnRopeClear, fnRopeAdd, fnRopeCount, fnRopeItem, fnRopeRemRng,
                    fnMgListCount, fnMgListItem, fnMgListRemAt,
                    fnIntListItem, fnVecListItem,
                    fnDataPath, fnPathComb, fnFileExists, fnFileDelete);
                ropeMgr.Methods.Add(mInEngineStep);

                // ── 10. PB_SyncFlags() : void ─────────────────────────────────
                var mSyncFlags = BuildSyncFlagsMethod(
                    trVoid, trBool, trInt32, trString, eventMgr,
                    fldNoErrors, fldTick, fldEngineMode, fldEngineBudget, fldLastSeasonal,
                    fRmFailed, fRmWrongPin, fRmGiveAngle,
                    fnDataPath, fnPathComb, fnFileExists, fnFileDelete, fnFileRead, fnStrTrim, fnIntParse,
                    fnSetRunBg, fnObjBool, mExportState, mFocusPin, mReadSeasonal, mEvtGetInst, mEvtFind);
                ropeMgr.Methods.Add(mSyncFlags);

                // ── 11. Hook RopeManager::Update ──────────────────────────────
                ExpandShortBranches(mRmUpdate.Body);
                var updIl = mRmUpdate.Body.GetILProcessor();
                var updFirst = mRmUpdate.Body.Instructions[0];
                updIl.InsertBefore(updFirst, updIl.Create(OpCodes.Ldarg_0));
                updIl.InsertBefore(updFirst, updIl.Create(OpCodes.Call, mSyncFlags));
                updIl.InsertBefore(updFirst, updIl.Create(OpCodes.Ldarg_0));
                updIl.InsertBefore(updFirst, updIl.Create(OpCodes.Call, mInEngineStep));

                // ── 12. Hook MouseCursor::LateUpdate (orbita visibile rocchetto in-game!) ──
                ExpandShortBranches(mMcLateUpdate.Body);
                var mcIl = mMcLateUpdate.Body.GetILProcessor();
                var mcFirst = mMcLateUpdate.Body.Instructions[0];
                mcIl.InsertBefore(mcFirst, mcIl.Create(OpCodes.Ldarg_0));
                mcIl.InsertBefore(mcFirst, mcIl.Create(OpCodes.Call, mDriveCursor));
                mcIl.InsertBefore(mcFirst, mcIl.Create(OpCodes.Brfalse, mcFirst));
                mcIl.InsertBefore(mcFirst, mcIl.Create(OpCodes.Ret));

                // ── 13. Hook EventManager::FindCurrentEvent ───────────────────
                ExpandShortBranches(mEvtFind.Body);
                var evtIl = mEvtFind.Body.GetILProcessor();
                var evtFirst = mEvtFind.Body.Instructions[0];
                evtIl.InsertBefore(evtFirst, evtIl.Create(OpCodes.Ldarg_0));
                evtIl.InsertBefore(evtFirst, evtIl.Create(OpCodes.Call, mApplySeasonal));
                evtIl.InsertBefore(evtFirst, evtIl.Create(OpCodes.Brfalse, evtFirst));
                evtIl.InsertBefore(evtFirst, evtIl.Create(OpCodes.Ret));

                // ── 14. Hook SnowEffect::Start (Anti-Neve se Evento == 0) ─────
                ExpandShortBranches(mSnowStart.Body);
                var snowIl = mSnowStart.Body.GetILProcessor();
                var snowFirst = mSnowStart.Body.Instructions[0];
                snowIl.InsertBefore(snowFirst, snowIl.Create(OpCodes.Call, mReadSeasonal));
                snowIl.InsertBefore(snowFirst, snowIl.Create(OpCodes.Brtrue, snowFirst));
                snowIl.InsertBefore(snowFirst, snowIl.Create(OpCodes.Ret));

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

    // ═══════════════════════════════════════════════════════════════════════════
    // BUILDERS METODI IL
    // ═══════════════════════════════════════════════════════════════════════════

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
        var lblRetMinus1 = il.Create(OpCodes.Ldc_I4_M1);

        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldstr, SeasonalCfgFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblRetMinus1));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileRead));
        il.Append(il.Create(OpCodes.Callvirt, fnStrTrim));
        il.Append(il.Create(OpCodes.Ldloca, vVal));
        il.Append(il.Create(OpCodes.Call, fnIntParse));
        il.Append(il.Create(OpCodes.Brfalse, lblRetMinus1));

        il.Append(il.Create(OpCodes.Ldloc, vVal));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetMinus1);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildApplySeasonalMethod(
        TypeReference trBool, TypeReference trInt32,
        TypeDefinition eventMgr, TypeDefinition eventData,
        MethodDefinition mReadSeasonal,
        FieldDefinition fEvtEvents, FieldDefinition fEvtCurrent, FieldDefinition fEvtInit,
        FieldDefinition fEvtPartSys, FieldDefinition fEvtDataName,
        MethodReference fnObjBool, MethodReference fnObjDestroy)
    {
        var m = new MethodDefinition(MethodApplySeasonal, MethodAttributes.Public | MethodAttributes.Static, trBool);
        m.Parameters.Add(new ParameterDefinition("em", ParameterAttributes.None, eventMgr));
        m.Body.InitLocals = true;
        var vCode  = new VariableDefinition(trInt32);
        var vIdx   = new VariableDefinition(trInt32);
        var vFound = new VariableDefinition(trInt32);
        m.Body.Variables.Add(vCode);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vFound);

        var il = m.Body.GetILProcessor();
        var lblRetFalse = il.Create(OpCodes.Ldc_I4_0);
        var lblRetTrue  = il.Create(OpCodes.Ldc_I4_1);

        il.Append(il.Create(OpCodes.Call, mReadSeasonal));
        il.Append(il.Create(OpCodes.Stloc, vCode));
        il.Append(il.Create(OpCodes.Ldloc, vCode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRetFalse));

        var lblAfterDestroy = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtPartSys));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterDestroy));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtPartSys));
        il.Append(il.Create(OpCodes.Call, fnObjDestroy));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldnull));
        il.Append(il.Create(OpCodes.Stfld, fEvtPartSys));

        il.Append(lblAfterDestroy);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fEvtInit));

        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Stloc, vFound));

        var lblSetCurrent = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldloc, vCode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Beq, lblSetCurrent));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Brfalse, lblSetCurrent));

        var lblLoopChk  = il.Create(OpCodes.Ldloc, vIdx);
        var lblLoopBody = il.Create(OpCodes.Ldarg_0);
        var lblLoopNext = il.Create(OpCodes.Ldloc, vIdx);

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        il.Append(il.Create(OpCodes.Br, lblLoopChk));

        il.Append(lblLoopBody);
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Ldelema, eventData));
        il.Append(il.Create(OpCodes.Ldfld, fEvtDataName));
        il.Append(il.Create(OpCodes.Ldloc, vCode));
        il.Append(il.Create(OpCodes.Bne_Un, lblLoopNext));

        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Stloc, vFound));
        il.Append(il.Create(OpCodes.Br, lblSetCurrent));

        il.Append(lblLoopNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblLoopChk);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fEvtEvents));
        il.Append(il.Create(OpCodes.Ldlen));
        il.Append(il.Create(OpCodes.Conv_I4));
        il.Append(il.Create(OpCodes.Blt, lblLoopBody));

        il.Append(lblSetCurrent);
        il.Append(il.Create(OpCodes.Ldloc, vFound));
        il.Append(il.Create(OpCodes.Stfld, fEvtCurrent));
        il.Append(lblRetTrue);
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetFalse);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildExportStateMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trString,
        TypeDefinition clsType, TypeDefinition lvlData, TypeDefinition routeData,
        MethodDefinition mClsGetInst, FieldDefinition fClsLevelData, FieldDefinition fClsSaveData, FieldDefinition fClsGameOver,
        FieldDefinition fLvlPins, FieldDefinition fLvlRoutes, FieldDefinition fSaveRoutesDone, FieldDefinition fRouteInsts,
        FieldDefinition fRmSelectedRoute, FieldDefinition fRmCurrInst,
        MethodReference fnObjBool, MethodReference fnPinListCount, MethodReference fnRouteListCount,
        MethodReference fnRouteListItem, MethodReference fnInstListCount,
        MethodReference fnDataPath, MethodReference fnPathComb, MethodReference fnFileWrite,
        MethodReference fnIntToStr, MethodReference fnStrConcatA)
    {
        var m = new MethodDefinition(MethodExportState, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vCls        = new VariableDefinition(clsType);
        var vLvl        = new VariableDefinition(lvlData);
        var vTotalRts   = new VariableDefinition(trInt32);
        var vRemRts     = new VariableDefinition(trInt32);
        var vTotalPins  = new VariableDefinition(trInt32);
        var vSelRoute   = new VariableDefinition(trInt32);
        var vCurrStep   = new VariableDefinition(trInt32);
        var vTotalSteps = new VariableDefinition(trInt32);
        var vGameOver   = new VariableDefinition(trInt32);
        var vIdx        = new VariableDefinition(trInt32);
        var vRoute      = new VariableDefinition(routeData);
        var vParts      = new VariableDefinition(new ArrayType(trString));
        m.Body.Variables.Add(vCls);
        m.Body.Variables.Add(vLvl);
        m.Body.Variables.Add(vTotalRts);
        m.Body.Variables.Add(vRemRts);
        m.Body.Variables.Add(vTotalPins);
        m.Body.Variables.Add(vSelRoute);
        m.Body.Variables.Add(vCurrStep);
        m.Body.Variables.Add(vTotalSteps);
        m.Body.Variables.Add(vGameOver);
        m.Body.Variables.Add(vIdx);
        m.Body.Variables.Add(vRoute);
        m.Body.Variables.Add(vParts);

        var il = m.Body.GetILProcessor();
        var lblRet = il.Create(OpCodes.Ret);

        il.Append(il.Create(OpCodes.Call, mClsGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCls));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsLevelData));
        il.Append(il.Create(OpCodes.Stloc, vLvl));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListCount));
        il.Append(il.Create(OpCodes.Stloc, vTotalRts));

        var lblAfterPins = il.Create(OpCodes.Ldloc, vTotalRts);
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterPins));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Callvirt, fnPinListCount));
        il.Append(il.Create(OpCodes.Stloc, vTotalPins));

        il.Append(lblAfterPins);
        il.Append(il.Create(OpCodes.Stloc, vRemRts));

        var lblAfterRem = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsSaveData));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterRem));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsSaveData));
        il.Append(il.Create(OpCodes.Ldfld, fSaveRoutesDone));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterRem));

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vRemRts));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vIdx));
        var lblRemChk  = il.Create(OpCodes.Ldloc, vIdx);
        var lblRemBody = il.Create(OpCodes.Ldloc, vCls);
        var lblRemNext = il.Create(OpCodes.Ldloc, vIdx);
        il.Append(il.Create(OpCodes.Br, lblRemChk));

        il.Append(lblRemBody);
        il.Append(il.Create(OpCodes.Ldfld, fClsSaveData));
        il.Append(il.Create(OpCodes.Ldfld, fSaveRoutesDone));
        il.Append(il.Create(OpCodes.Ldloc, vIdx));
        il.Append(il.Create(OpCodes.Ldelem_U1));
        il.Append(il.Create(OpCodes.Brtrue, lblRemNext));
        il.Append(il.Create(OpCodes.Ldloc, vRemRts));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vRemRts));

        il.Append(lblRemNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vIdx));

        il.Append(lblRemChk);
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsSaveData));
        il.Append(il.Create(OpCodes.Ldfld, fSaveRoutesDone));
        il.Append(il.Create(OpCodes.Ldlen));
        il.Append(il.Create(OpCodes.Conv_I4));
        il.Append(il.Create(OpCodes.Blt, lblRemBody));

        il.Append(lblAfterRem);
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Stloc, vSelRoute));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmCurrInst));
        il.Append(il.Create(OpCodes.Stloc, vCurrStep));

        var lblAfterSteps = il.Create(OpCodes.Ldloc, vCls);
        il.Append(il.Create(OpCodes.Ldloc, vSelRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblAfterSteps));
        il.Append(il.Create(OpCodes.Ldloc, vSelRoute));
        il.Append(il.Create(OpCodes.Ldloc, vTotalRts));
        il.Append(il.Create(OpCodes.Bge, lblAfterSteps));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Ldloc, vSelRoute));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListItem));
        il.Append(il.Create(OpCodes.Stloc, vRoute));

        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterSteps));
        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Callvirt, fnInstListCount));
        il.Append(il.Create(OpCodes.Stloc, vTotalSteps));

        il.Append(lblAfterSteps);
        il.Append(il.Create(OpCodes.Ldfld, fClsGameOver));
        il.Append(il.Create(OpCodes.Stloc, vGameOver));

        il.Append(il.Create(OpCodes.Ldc_I4, 15));
        il.Append(il.Create(OpCodes.Newarr, trString));
        il.Append(il.Create(OpCodes.Stloc, vParts));

        void SetPartLiteral(int idx, string lit)
        {
            il.Append(il.Create(OpCodes.Ldloc, vParts));
            il.Append(il.Create(OpCodes.Ldc_I4, idx));
            il.Append(il.Create(OpCodes.Ldstr, lit));
            il.Append(il.Create(OpCodes.Stelem_Ref));
        }

        void SetPartInt(int idx, VariableDefinition vInt)
        {
            il.Append(il.Create(OpCodes.Ldloc, vParts));
            il.Append(il.Create(OpCodes.Ldc_I4, idx));
            il.Append(il.Create(OpCodes.Ldloca, vInt));
            il.Append(il.Create(OpCodes.Call, fnIntToStr));
            il.Append(il.Create(OpCodes.Stelem_Ref));
        }

        SetPartLiteral(0, "WLP,");
        SetPartInt(1, vTotalRts);
        SetPartLiteral(2, ",");
        SetPartInt(3, vRemRts);
        SetPartLiteral(4, ",");
        SetPartInt(5, vTotalPins);
        SetPartLiteral(6, ",");
        SetPartInt(7, vSelRoute);
        SetPartLiteral(8, ",");
        SetPartInt(9, vCurrStep);
        SetPartLiteral(10, ",");
        SetPartInt(11, vTotalSteps);
        SetPartLiteral(12, ",");
        SetPartInt(13, vGameOver);
        SetPartLiteral(14, "\n");

        il.Append(il.Create(OpCodes.Call, fnDataPath));
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldstr, StateFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Ldloc, vParts));
        il.Append(il.Create(OpCodes.Call, fnStrConcatA));
        il.Append(il.Create(OpCodes.Call, fnFileWrite));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildFocusPinMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trVec3,
        TypeDefinition clsType, TypeDefinition lvlData, TypeDefinition routeData, TypeDefinition routeInst,
        TypeDefinition pinData, TypeDefinition camCtrl,
        MethodDefinition mClsGetInst, FieldDefinition fClsLevelData, FieldDefinition fLvlRoutes, FieldDefinition fLvlPins, FieldDefinition fLvlOffset,
        FieldDefinition fRouteInsts, FieldDefinition fInstPinIdx, FieldDefinition fPinPos,
        FieldDefinition fRmSelectedRoute, FieldDefinition fRmCurrInst,
        MethodReference fnObjBool, MethodReference fnRouteListCount, MethodReference fnRouteListItem,
        MethodReference fnInstListCount, MethodReference fnInstListItem, MethodReference fnPinListCount, MethodReference fnPinListItem,
        MethodDefinition mCamGetInst, FieldDefinition fCamTargetPos, FieldDefinition fCamTargetSize, FieldDefinition fCamZoomedOut,
        FieldReference fVec2X, FieldReference fVec2Y, FieldReference fVec3X, FieldReference fVec3Y, MethodReference fnVec3Ctor3)
    {
        var m = new MethodDefinition(MethodFocusPin, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vCls    = new VariableDefinition(clsType);
        var vLvl    = new VariableDefinition(lvlData);
        var vRoute  = new VariableDefinition(routeData);
        var vInst   = new VariableDefinition(routeInst);
        var vPin    = new VariableDefinition(pinData);
        var vCam    = new VariableDefinition(camCtrl);
        var vStep   = new VariableDefinition(trInt32);
        var vPinIdx = new VariableDefinition(trInt32);
        var vPos    = new VariableDefinition(trVec3);
        m.Body.Variables.Add(vCls);
        m.Body.Variables.Add(vLvl);
        m.Body.Variables.Add(vRoute);
        m.Body.Variables.Add(vInst);
        m.Body.Variables.Add(vPin);
        m.Body.Variables.Add(vCam);
        m.Body.Variables.Add(vStep);
        m.Body.Variables.Add(vPinIdx);
        m.Body.Variables.Add(vPos);

        var il = m.Body.GetILProcessor();
        var lblRet = il.Create(OpCodes.Ret);

        il.Append(il.Create(OpCodes.Call, mClsGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCls));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsLevelData));
        il.Append(il.Create(OpCodes.Stloc, vLvl));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListCount));
        il.Append(il.Create(OpCodes.Bge, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListItem));
        il.Append(il.Create(OpCodes.Stloc, vRoute));

        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmCurrInst));
        il.Append(il.Create(OpCodes.Stloc, vStep));

        var lblStepOk = il.Create(OpCodes.Ldloc, vStep);
        il.Append(il.Create(OpCodes.Ldloc, vStep));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bge, lblStepOk));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vStep));

        il.Append(lblStepOk);
        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Callvirt, fnInstListCount));
        il.Append(il.Create(OpCodes.Bge, lblRet));

        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Ldloc, vStep));
        il.Append(il.Create(OpCodes.Callvirt, fnInstListItem));
        il.Append(il.Create(OpCodes.Stloc, vInst));

        il.Append(il.Create(OpCodes.Ldloca, vInst));
        il.Append(il.Create(OpCodes.Ldfld, fInstPinIdx));
        il.Append(il.Create(OpCodes.Stloc, vPinIdx));

        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRet));
        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Callvirt, fnPinListCount));
        il.Append(il.Create(OpCodes.Bge, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnPinListItem));
        il.Append(il.Create(OpCodes.Stloc, vPin));

        il.Append(il.Create(OpCodes.Ldloca, vPin));
        il.Append(il.Create(OpCodes.Ldfld, fPinPos));
        il.Append(il.Create(OpCodes.Stloc, vPos));

        il.Append(il.Create(OpCodes.Call, mCamGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCam));
        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldloca, vPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3X));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldflda, fLvlOffset));
        il.Append(il.Create(OpCodes.Ldfld, fVec2X));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloca, vPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3Y));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldflda, fLvlOffset));
        il.Append(il.Create(OpCodes.Ldfld, fVec2Y));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldc_R4, -10.0f));
        il.Append(il.Create(OpCodes.Newobj, fnVec3Ctor3));
        il.Append(il.Create(OpCodes.Stfld, fCamTargetPos));

        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldc_R4, 18.0f));
        il.Append(il.Create(OpCodes.Stfld, fCamTargetSize));

        il.Append(il.Create(OpCodes.Ldloc, vCam));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fCamZoomedOut));

        il.Append(lblRet);
        return m;
    }

    private static MethodDefinition BuildAppendPointMethod(
        TypeReference trVoid, TypeReference trSingle, TypeReference trInt16, TypeReference trInt32, TypeReference trVec3,
        TypeDefinition ropePt,
        FieldDefinition fldPendingPoints, FieldDefinition fldPendingSteps, FieldDefinition fldPendingSpools,
        MethodReference fnVec3Ctor3, MethodDefinition mRmGetVisZ,
        MethodReference fnRopeCount, MethodReference fnRopeAdd, MethodReference fnIntListAdd, MethodReference fnVecListAdd,
        FieldDefinition fRpStuck, FieldDefinition fRpPos, FieldDefinition fRpVisPos, FieldDefinition fRpPin,
        MethodDefinition mVec3ToSer)
    {
        var m = new MethodDefinition(MethodAppendPt, MethodAttributes.Public, trVoid);
        var pX       = new ParameterDefinition("x", ParameterAttributes.None, trSingle);
        var pY       = new ParameterDefinition("y", ParameterAttributes.None, trSingle);
        var pPinId   = new ParameterDefinition("pinId", ParameterAttributes.None, trInt16);
        var pStepIdx = new ParameterDefinition("stepIdx", ParameterAttributes.None, trInt32);
        var pSpoolX  = new ParameterDefinition("spoolX", ParameterAttributes.None, trSingle);
        var pSpoolY  = new ParameterDefinition("spoolY", ParameterAttributes.None, trSingle);
        m.Parameters.Add(pX);
        m.Parameters.Add(pY);
        m.Parameters.Add(pPinId);
        m.Parameters.Add(pStepIdx);
        m.Parameters.Add(pSpoolX);
        m.Parameters.Add(pSpoolY);
        m.Body.InitLocals = true;

        var vPt  = new VariableDefinition(trVec3);
        var vVis = new VariableDefinition(trVec3);
        var vRp  = new VariableDefinition(ropePt);
        m.Body.Variables.Add(vPt);
        m.Body.Variables.Add(vVis);
        m.Body.Variables.Add(vRp);

        var il = m.Body.GetILProcessor();

        // vPt = new Vector3(x, y, 0f)
        il.Append(il.Create(OpCodes.Ldarg, pX));
        il.Append(il.Create(OpCodes.Ldarg, pY));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.0f));
        il.Append(il.Create(OpCodes.Newobj, fnVec3Ctor3));
        il.Append(il.Create(OpCodes.Stloc, vPt));

        // vVis = this.GetVisualZPos(vPt, PB_PendingPoints.Count)
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vPt));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Call, mRmGetVisZ));
        il.Append(il.Create(OpCodes.Stloc, vVis));

        // vRp = new RopePoint { stuck = true, pos = vPt, visualPos = vVis, pin = pinId }
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Initobj, ropePt));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fRpStuck));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldloc, vPt));
        il.Append(il.Create(OpCodes.Call, mVec3ToSer));
        il.Append(il.Create(OpCodes.Stfld, fRpPos));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldloc, vVis));
        il.Append(il.Create(OpCodes.Call, mVec3ToSer));
        il.Append(il.Create(OpCodes.Stfld, fRpVisPos));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldarg, pPinId));
        il.Append(il.Create(OpCodes.Stfld, fRpPin));

        // PB_PendingPoints.Add(vRp)
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldloc, vRp));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeAdd));

        // PB_PendingSteps.Add(stepIdx)
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Ldarg, pStepIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnIntListAdd));

        // PB_PendingSpools.Add(new Vector3(spoolX, spoolY, 0f))
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingSpools));
        il.Append(il.Create(OpCodes.Ldarg, pSpoolX));
        il.Append(il.Create(OpCodes.Ldarg, pSpoolY));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.0f));
        il.Append(il.Create(OpCodes.Newobj, fnVec3Ctor3));
        il.Append(il.Create(OpCodes.Callvirt, fnVecListAdd));

        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildRoutePointsMethod(
        TypeReference trBool, TypeReference trInt16, TypeReference trInt32, TypeReference trSingle, TypeReference trVec3,
        TypeDefinition clsType, TypeDefinition lvlData, TypeDefinition routeData, TypeDefinition routeInst, TypeDefinition pinData,
        FieldDefinition fldPendingPoints, FieldDefinition fldPendingSteps, FieldDefinition fldPendingSpools,
        MethodDefinition mClsGetInst, FieldDefinition fClsLevelData, FieldDefinition fLvlRoutes, FieldDefinition fLvlPins, FieldDefinition fLvlOffset,
        FieldDefinition fRouteInsts, FieldDefinition fInstPinIdx, FieldDefinition fInstRotation, FieldDefinition fInstWrap, FieldDefinition fPinPos,
        MethodReference fnObjBool, MethodReference fnRopeCtor, MethodReference fnIntListCtor, MethodReference fnVecListCtor, MethodReference fnRopeCount,
        MethodReference fnRouteListCount, MethodReference fnRouteListItem,
        MethodReference fnInstListCount, MethodReference fnInstListItem,
        MethodReference fnPinListCount, MethodReference fnPinListItem,
        FieldReference fVec2X, FieldReference fVec2Y, FieldReference fVec3X, FieldReference fVec3Y,
        MethodReference fnMathAtan2, MethodReference fnMathCos, MethodReference fnMathSin,
        MethodReference fnMathAcos, MethodReference fnMathSqrt, MethodReference fnMathCeil, MethodReference fnMathClamp,
        MethodDefinition mAppendPt)
    {
        const float PinR   = 0.55f;
        const float Pi     = 3.14159265f;
        const float TwoPi  = 6.28318530f;
        const float HalfPi = 1.57079633f;

        var m = new MethodDefinition(MethodBuildPoints, MethodAttributes.Public, trBool);
        m.Parameters.Add(new ParameterDefinition("routeIdx", ParameterAttributes.None, trInt32));
        m.Body.InitLocals = true;

        var vCls     = new VariableDefinition(clsType);
        var vLvl     = new VariableDefinition(lvlData);
        var vRoute   = new VariableDefinition(routeData);
        var vInst    = new VariableDefinition(routeInst);
        var vPin     = new VariableDefinition(pinData);
        var vPos     = new VariableDefinition(trVec3);
        var vN       = new VariableDefinition(trInt32);
        var vK       = new VariableDefinition(trInt32);
        var vJ       = new VariableDefinition(trInt32);
        var vPinIdx  = new VariableDefinition(trInt32);
        var vCx      = new VariableDefinition(new ArrayType(trSingle));
        var vCy      = new VariableDefinition(new ArrayType(trSingle));
        var vS       = new VariableDefinition(new ArrayType(trSingle));
        var vThIn    = new VariableDefinition(new ArrayType(trSingle));
        var vThOut   = new VariableDefinition(new ArrayType(trSingle));
        var vWrap    = new VariableDefinition(new ArrayType(trBool));
        var vPinIds  = new VariableDefinition(new ArrayType(trInt16));
        var vDx      = new VariableDefinition(trSingle);
        var vDy      = new VariableDefinition(trSingle);
        var vDist    = new VariableDefinition(trSingle);
        var vAlpha   = new VariableDefinition(trSingle);
        var vPhi     = new VariableDefinition(trSingle);
        var vStartA  = new VariableDefinition(trSingle);
        var vSweep   = new VariableDefinition(trSingle);
        var vSteps   = new VariableDefinition(trInt32);
        var vAng     = new VariableDefinition(trSingle);
        var vCosA    = new VariableDefinition(trSingle);
        var vSinA    = new VariableDefinition(trSingle);
        var vX0      = new VariableDefinition(trSingle);
        var vY0      = new VariableDefinition(trSingle);
        var vX1      = new VariableDefinition(trSingle);
        var vY1      = new VariableDefinition(trSingle);
        var vUx      = new VariableDefinition(trSingle);
        var vUy      = new VariableDefinition(trSingle);
        var vT       = new VariableDefinition(trSingle);
        var vPx      = new VariableDefinition(trSingle);
        var vPy      = new VariableDefinition(trSingle);

        VariableDefinition[] allVars =
        {
            vCls, vLvl, vRoute, vInst, vPin, vPos, vN, vK, vJ, vPinIdx,
            vCx, vCy, vS, vThIn, vThOut, vWrap, vPinIds,
            vDx, vDy, vDist, vAlpha, vPhi, vStartA, vSweep, vSteps, vAng, vCosA, vSinA,
            vX0, vY0, vX1, vY1, vUx, vUy, vT, vPx, vPy
        };
        foreach (var v in allVars)
            m.Body.Variables.Add(v);

        var il = m.Body.GetILProcessor();
        var lblRetFalse = il.Create(OpCodes.Ldc_I4_0);

        il.Append(il.Create(OpCodes.Call, mClsGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCls));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsLevelData));
        il.Append(il.Create(OpCodes.Stloc, vLvl));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRetFalse));
        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListCount));
        il.Append(il.Create(OpCodes.Bge, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlRoutes));
        il.Append(il.Create(OpCodes.Ldarg_1));
        il.Append(il.Create(OpCodes.Callvirt, fnRouteListItem));
        il.Append(il.Create(OpCodes.Stloc, vRoute));

        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldloca, vRoute));
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Callvirt, fnInstListCount));
        il.Append(il.Create(OpCodes.Stloc, vN));

        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trSingle)); il.Append(il.Create(OpCodes.Stloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trSingle)); il.Append(il.Create(OpCodes.Stloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trSingle)); il.Append(il.Create(OpCodes.Stloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trSingle)); il.Append(il.Create(OpCodes.Stloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trSingle)); il.Append(il.Create(OpCodes.Stloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trBool));   il.Append(il.Create(OpCodes.Stloc, vWrap));
        il.Append(il.Create(OpCodes.Ldloc, vN)); il.Append(il.Create(OpCodes.Newarr, trInt16));  il.Append(il.Create(OpCodes.Stloc, vPinIds));

        il.Append(il.Create(OpCodes.Newobj, fnRopeCtor));    il.Append(il.Create(OpCodes.Stsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Newobj, fnIntListCtor)); il.Append(il.Create(OpCodes.Stsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Newobj, fnVecListCtor)); il.Append(il.Create(OpCodes.Stsfld, fldPendingSpools));

        // ── PASS 1: posizioni pioli, senso, wrap, pinId ──
        var lblP1Chk  = il.Create(OpCodes.Ldloc, vK);
        var lblP1Body = il.Create(OpCodes.Ldloca, vRoute);
        var lblP1Next = il.Create(OpCodes.Ldloc, vK);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vK));
        il.Append(il.Create(OpCodes.Br, lblP1Chk));

        il.Append(lblP1Body);
        il.Append(il.Create(OpCodes.Ldfld, fRouteInsts));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Callvirt, fnInstListItem));
        il.Append(il.Create(OpCodes.Stloc, vInst));

        il.Append(il.Create(OpCodes.Ldloca, vInst));
        il.Append(il.Create(OpCodes.Ldfld, fInstPinIdx));
        il.Append(il.Create(OpCodes.Stloc, vPinIdx));

        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblRetFalse));
        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Callvirt, fnPinListCount));
        il.Append(il.Create(OpCodes.Bge, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldfld, fLvlPins));
        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnPinListItem));
        il.Append(il.Create(OpCodes.Stloc, vPin));

        il.Append(il.Create(OpCodes.Ldloca, vPin));
        il.Append(il.Create(OpCodes.Ldfld, fPinPos));
        il.Append(il.Create(OpCodes.Stloc, vPos));

        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloca, vPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3X));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldflda, fLvlOffset));
        il.Append(il.Create(OpCodes.Ldfld, fVec2X));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stelem_R4));

        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloca, vPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3Y));
        il.Append(il.Create(OpCodes.Ldloc, vLvl));
        il.Append(il.Create(OpCodes.Ldflda, fLvlOffset));
        il.Append(il.Create(OpCodes.Ldfld, fVec2Y));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stelem_R4));

        var lblP1Ccw = il.Create(OpCodes.Ldc_R4, 1.0f);
        var lblP1StS = il.Create(OpCodes.Stelem_R4);
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloca, vInst));
        il.Append(il.Create(OpCodes.Ldfld, fInstRotation));
        il.Append(il.Create(OpCodes.Brtrue, lblP1Ccw));
        il.Append(il.Create(OpCodes.Ldc_R4, -1.0f));
        il.Append(il.Create(OpCodes.Br, lblP1StS));
        il.Append(lblP1Ccw);
        il.Append(lblP1StS);

        il.Append(il.Create(OpCodes.Ldloc, vWrap));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloca, vInst));
        il.Append(il.Create(OpCodes.Ldfld, fInstWrap));
        il.Append(il.Create(OpCodes.Stelem_I1));

        il.Append(il.Create(OpCodes.Ldloc, vPinIds));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloc, vPinIdx));
        il.Append(il.Create(OpCodes.Conv_I2));
        il.Append(il.Create(OpCodes.Stelem_I2));

        il.Append(lblP1Next);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vK));
        il.Append(lblP1Chk);
        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Blt, lblP1Body));

        // ── PASS 2: tangenti esterne/incrociate tra coppie (k, k+1) ──
        var lblP2Chk  = il.Create(OpCodes.Ldloc, vK);
        var lblP2Body = il.Create(OpCodes.Ldloc, vCx);
        var lblP2Next = il.Create(OpCodes.Ldloc, vK);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vK));
        il.Append(il.Create(OpCodes.Br, lblP2Chk));

        il.Append(lblP2Body);
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vDx));

        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vDy));

        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Call, fnMathSqrt));
        il.Append(il.Create(OpCodes.Stloc, vDist));

        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Call, fnMathAtan2));
        il.Append(il.Create(OpCodes.Stloc, vAlpha));

        var lblOppSense = il.Create(OpCodes.Ldloc, vDist);
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Bne_Un, lblOppSense));

        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloc, vAlpha));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, HalfPi));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stelem_R4));

        il.Append(il.Create(OpCodes.Ldloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Stelem_R4));
        il.Append(il.Create(OpCodes.Br, lblP2Next));

        var lblDistOk = il.Create(OpCodes.Ldc_R4, 2.0f * PinR);
        il.Append(lblOppSense);
        il.Append(il.Create(OpCodes.Ldc_R4, 1.12f));
        il.Append(il.Create(OpCodes.Bge, lblDistOk));
        il.Append(il.Create(OpCodes.Ldc_R4, 1.12f));
        il.Append(il.Create(OpCodes.Stloc, vDist));

        il.Append(lblDistOk);
        il.Append(il.Create(OpCodes.Ldloc, vDist));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Ldc_R4, -0.98f));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.98f));
        il.Append(il.Create(OpCodes.Call, fnMathClamp));
        il.Append(il.Create(OpCodes.Call, fnMathAcos));
        il.Append(il.Create(OpCodes.Stloc, vPhi));

        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloc, vAlpha));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vPhi));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stelem_R4));

        il.Append(il.Create(OpCodes.Ldloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, Pi));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stelem_R4));

        il.Append(lblP2Next);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vK));
        il.Append(lblP2Chk);
        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Blt, lblP2Body));

        // ── PASS 3: archi attorno ai pioli + orbita rocchetto + tangenti dritte ──
        var lblP3Chk  = il.Create(OpCodes.Ldloc, vK);
        var lblP3Body = il.Create(OpCodes.Ldloc, vN);
        var lblP3Next = il.Create(OpCodes.Ldloc, vK);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vK));
        il.Append(il.Create(OpCodes.Br, lblP3Chk));

        var lblNotSingle = il.Create(OpCodes.Ldloc, vK);
        var lblNotFirst  = il.Create(OpCodes.Ldloc, vK);
        var lblMiddlePin = il.Create(OpCodes.Ldloc, vThIn);
        var lblEmitArc   = il.Create(OpCodes.Ldloc, vSweep);

        il.Append(lblP3Body);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Bne_Un, lblNotSingle));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.0f));
        il.Append(il.Create(OpCodes.Stloc, vStartA));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Stloc, vSweep));
        il.Append(il.Create(OpCodes.Br, lblEmitArc));

        il.Append(lblNotSingle);
        il.Append(il.Create(OpCodes.Brtrue, lblNotFirst));
        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vStartA));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Stloc, vSweep));
        il.Append(il.Create(OpCodes.Br, lblEmitArc));

        il.Append(lblNotFirst);
        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Bne_Un, lblMiddlePin));
        il.Append(il.Create(OpCodes.Ldloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Stloc, vStartA));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Stloc, vSweep));
        il.Append(il.Create(OpCodes.Br, lblEmitArc));

        il.Append(lblMiddlePin);
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Stloc, vStartA));

        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vStartA));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Stloc, vSweep));

        var lblNormLow = il.Create(OpCodes.Ldloc, vSweep);
        var lblNormHi  = il.Create(OpCodes.Ldloc, vSweep);
        il.Append(lblNormLow);
        il.Append(il.Create(OpCodes.Ldc_R4, 0.0f));
        il.Append(il.Create(OpCodes.Bge, lblNormHi));
        il.Append(il.Create(OpCodes.Ldloc, vSweep));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vSweep));
        il.Append(il.Create(OpCodes.Br, lblNormLow));

        var lblChkWrap = il.Create(OpCodes.Ldloc, vWrap);
        il.Append(lblNormHi);
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Blt, lblChkWrap));
        il.Append(il.Create(OpCodes.Ldloc, vSweep));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vSweep));
        il.Append(il.Create(OpCodes.Br, lblNormHi));

        il.Append(lblChkWrap);
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_U1));
        il.Append(il.Create(OpCodes.Brfalse, lblEmitArc));
        il.Append(il.Create(OpCodes.Ldloc, vSweep));
        il.Append(il.Create(OpCodes.Ldc_R4, TwoPi));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vSweep));

        // steps = max(2, CeilToInt(sweep * 5.5f))
        il.Append(lblEmitArc);
        il.Append(il.Create(OpCodes.Ldc_R4, PinR * 10.0f));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Call, fnMathCeil));
        il.Append(il.Create(OpCodes.Stloc, vSteps));

        var lblStepsOk = il.Create(OpCodes.Ldc_I4_0);
        il.Append(il.Create(OpCodes.Ldloc, vSteps));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Bge, lblStepsOk));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Stloc, vSteps));

        // for (j = 0; j <= steps; j++)
        var lblArcChk  = il.Create(OpCodes.Ldloc, vJ);
        var lblArcBody = il.Create(OpCodes.Ldloc, vStartA);
        il.Append(lblStepsOk);
        il.Append(il.Create(OpCodes.Stloc, vJ));
        il.Append(il.Create(OpCodes.Br, lblArcChk));

        il.Append(lblArcBody);
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldloc, vSweep));
        il.Append(il.Create(OpCodes.Ldloc, vJ));
        il.Append(il.Create(OpCodes.Conv_R4));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldloc, vSteps));
        il.Append(il.Create(OpCodes.Conv_R4));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vAng));

        il.Append(il.Create(OpCodes.Ldloc, vAng));
        il.Append(il.Create(OpCodes.Call, fnMathCos));
        il.Append(il.Create(OpCodes.Stloc, vCosA));

        il.Append(il.Create(OpCodes.Ldloc, vAng));
        il.Append(il.Create(OpCodes.Call, fnMathSin));
        il.Append(il.Create(OpCodes.Stloc, vSinA));

        // PB_AppendPoint(cx[k]+0.55*cosA, cy[k]+0.55*sinA, pinIds[k], k,
        //                cx[k]+0.82*cosA - 0.85*s[k]*sinA, cy[k]+0.82*sinA + 0.85*s[k]*cosA)
        il.Append(il.Create(OpCodes.Ldarg_0));

        // x
        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vCosA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));

        // y
        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vSinA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));

        // pinId, stepIdx
        il.Append(il.Create(OpCodes.Ldloc, vPinIds));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_I2));
        il.Append(il.Create(OpCodes.Ldloc, vK));

        // spoolX = cx[k] + 0.82*cosA - 0.85*s[k]*sinA
        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.82f));
        il.Append(il.Create(OpCodes.Ldloc, vCosA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.85f));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldloc, vSinA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Sub));

        // spoolY = cy[k] + 0.82*sinA + 0.85*s[k]*cosA
        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.82f));
        il.Append(il.Create(OpCodes.Ldloc, vSinA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.85f));
        il.Append(il.Create(OpCodes.Ldloc, vS));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldloc, vCosA));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));

        il.Append(il.Create(OpCodes.Call, mAppendPt));

        il.Append(il.Create(OpCodes.Ldloc, vJ));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vJ));

        il.Append(lblArcChk);
        il.Append(il.Create(OpCodes.Ldloc, vSteps));
        il.Append(il.Create(OpCodes.Ble, lblArcBody));

        // Segmento tangente dritto verso piolo k+1 (se k < N - 1)
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Bge, lblP3Next));

        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Call, fnMathCos));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vX0));

        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vThOut));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Call, fnMathSin));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vY0));

        il.Append(il.Create(OpCodes.Ldloc, vCx));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Call, fnMathCos));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vX1));

        il.Append(il.Create(OpCodes.Ldloc, vCy));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, PinR));
        il.Append(il.Create(OpCodes.Ldloc, vThIn));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldelem_R4));
        il.Append(il.Create(OpCodes.Call, fnMathSin));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vY1));

        il.Append(il.Create(OpCodes.Ldloc, vX1));
        il.Append(il.Create(OpCodes.Ldloc, vX0));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vDx));

        il.Append(il.Create(OpCodes.Ldloc, vY1));
        il.Append(il.Create(OpCodes.Ldloc, vY0));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vDy));

        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Call, fnMathSqrt));
        il.Append(il.Create(OpCodes.Stloc, vDist));

        il.Append(il.Create(OpCodes.Ldloc, vDist));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.01f));
        il.Append(il.Create(OpCodes.Blt, lblP3Next));

        // ux = dx / dist; uy = dy / dist; steps = CeilToInt(dist * 10f)
        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Ldloc, vDist));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Stloc, vUx));

        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Ldloc, vDist));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Stloc, vUy));

        il.Append(il.Create(OpCodes.Ldloc, vDist));
        il.Append(il.Create(OpCodes.Ldc_R4, 10.0f));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Call, fnMathCeil));
        il.Append(il.Create(OpCodes.Stloc, vSteps));

        var lblSegChk  = il.Create(OpCodes.Ldloc, vJ);
        var lblSegBody = il.Create(OpCodes.Ldloc, vJ);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stloc, vJ));
        il.Append(il.Create(OpCodes.Br, lblSegChk));

        il.Append(lblSegBody);
        il.Append(il.Create(OpCodes.Conv_R4));
        il.Append(il.Create(OpCodes.Ldloc, vSteps));
        il.Append(il.Create(OpCodes.Conv_R4));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Stloc, vT));

        il.Append(il.Create(OpCodes.Ldloc, vX0));
        il.Append(il.Create(OpCodes.Ldloc, vDx));
        il.Append(il.Create(OpCodes.Ldloc, vT));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vPx));

        il.Append(il.Create(OpCodes.Ldloc, vY0));
        il.Append(il.Create(OpCodes.Ldloc, vDy));
        il.Append(il.Create(OpCodes.Ldloc, vT));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vPy));

        // PB_AppendPoint(px, py, -1, k+1, px + 0.55*ux, py + 0.55*uy) -> indica il prossimo piolo k+1!
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vPx));
        il.Append(il.Create(OpCodes.Ldloc, vPy));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Conv_I2));
        il.Append(il.Create(OpCodes.Ldloc, vK));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloc, vPx));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.55f));
        il.Append(il.Create(OpCodes.Ldloc, vUx));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Ldloc, vPy));
        il.Append(il.Create(OpCodes.Ldc_R4, 0.55f));
        il.Append(il.Create(OpCodes.Ldloc, vUy));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Call, mAppendPt));

        il.Append(il.Create(OpCodes.Ldloc, vJ));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vJ));

        il.Append(lblSegChk);
        il.Append(il.Create(OpCodes.Ldloc, vSteps));
        il.Append(il.Create(OpCodes.Blt, lblSegBody));

        il.Append(lblP3Next);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vK));

        il.Append(lblP3Chk);
        il.Append(il.Create(OpCodes.Ldloc, vN));
        il.Append(il.Create(OpCodes.Blt, lblP3Body));

        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Blt, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetFalse);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildCloseAnimatedRouteMethod(
        TypeReference trBool, TypeReference trInt32,
        TypeDefinition clsType, TypeDefinition mouseCur,
        FieldDefinition fldPendingPoints, FieldDefinition fldPendingSteps, FieldDefinition fldPendingSpools,
        FieldDefinition fldPendingIdx, FieldDefinition fldPendingRoute,
        FieldDefinition fldPauseFrames, FieldDefinition fldTailCount, FieldDefinition fldHasSpoolPos,
        MethodDefinition mClsGetInst, MethodDefinition mClsCheckGameOver, FieldDefinition fClsSaveData, FieldDefinition fSaveRoutesDone,
        FieldDefinition fRmSelectedRoute, FieldDefinition fRmCurrInst, FieldDefinition fRmRope, FieldDefinition fRmHasTouchedPin,
        FieldDefinition fRmStartPin, FieldDefinition fRmCorrectPin, FieldDefinition fRmIgnoreMouse,
        MethodDefinition mRmCloseRope, MethodDefinition mRmCycleRoute, MethodDefinition mRmRefreshAll,
        MethodDefinition mMcGetInst, MethodDefinition mMcSetLifted,
        MethodReference fnObjBool, MethodReference fnRopeClear, MethodReference fnRopeAdd,
        MethodReference fnRopeCount, MethodReference fnRopeItem, MethodReference fnRopeSetItem)
    {
        var m = new MethodDefinition(MethodCloseAnim, MethodAttributes.Public, trBool);
        m.Body.InitLocals = true;
        var vCls    = new VariableDefinition(clsType);
        var vMc     = new VariableDefinition(mouseCur);
        var vI      = new VariableDefinition(trInt32);
        var vCnt    = new VariableDefinition(trInt32);
        var vCurCnt = new VariableDefinition(trInt32);
        m.Body.Variables.Add(vCls);
        m.Body.Variables.Add(vMc);
        m.Body.Variables.Add(vI);
        m.Body.Variables.Add(vCnt);
        m.Body.Variables.Add(vCurCnt);

        var il = m.Body.GetILProcessor();
        var lblRetFalse = il.Create(OpCodes.Ldc_I4_0);

        il.Append(il.Create(OpCodes.Call, mClsGetInst));
        il.Append(il.Create(OpCodes.Stloc, vCls));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        // Ripristina in-place tutti i RopePoint reali (preservando currentStaticIndex e i chunk già creati!)
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Stloc, vCnt));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Stloc, vCurCnt));

        var lblCopyChk  = il.Create(OpCodes.Ldloc, vI);
        var lblCopyBody = il.Create(OpCodes.Ldloc, vI);
        var lblCopyAdd  = il.Create(OpCodes.Ldarg_0);
        var lblCopyNext = il.Create(OpCodes.Ldloc, vI);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vI));
        il.Append(il.Create(OpCodes.Br, lblCopyChk));

        il.Append(lblCopyBody);
        il.Append(il.Create(OpCodes.Ldloc, vCurCnt));
        il.Append(il.Create(OpCodes.Bge, lblCopyAdd));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Ldloc, vI));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldloc, vI));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeItem));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeSetItem));
        il.Append(il.Create(OpCodes.Br, lblCopyNext));

        il.Append(lblCopyAdd);
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldloc, vI));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeItem));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeAdd));

        il.Append(lblCopyNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vI));

        il.Append(lblCopyChk);
        il.Append(il.Create(OpCodes.Ldloc, vCnt));
        il.Append(il.Create(OpCodes.Blt, lblCopyBody));

        // CloseRope() lega tutti i chunk dinamici (ropeId == -1) e chiude il tratto finale [currentStaticIndex..end]!
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, mRmCloseRope));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsSaveData));
        il.Append(il.Create(OpCodes.Ldfld, fSaveRoutesDone));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stelem_I1));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Callvirt, mClsCheckGameOver));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Call, mRmCycleRoute));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmCurrInst));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Stfld, fRmStartPin));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmCorrectPin));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmHasTouchedPin));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fRmIgnoreMouse));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeClear));

        var lblAfterMc = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Call, mMcGetInst));
        il.Append(il.Create(OpCodes.Stloc, vMc));
        il.Append(il.Create(OpCodes.Ldloc, vMc));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterMc));
        il.Append(il.Create(OpCodes.Ldloc, vMc));
        il.Append(il.Create(OpCodes.Callvirt, mMcSetLifted));

        il.Append(lblAfterMc);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Call, mRmRefreshAll));

        // Reset stato animazione + breve stacco 3 frame (~50ms) prima del prossimo filo
        il.Append(il.Create(OpCodes.Ldnull)); il.Append(il.Create(OpCodes.Stsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldnull)); il.Append(il.Create(OpCodes.Stsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Ldnull)); il.Append(il.Create(OpCodes.Stsfld, fldPendingSpools));
        il.Append(il.Create(OpCodes.Ldc_I4_0));  il.Append(il.Create(OpCodes.Stsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_M1)); il.Append(il.Create(OpCodes.Stsfld, fldPendingRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0));  il.Append(il.Create(OpCodes.Stsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Ldc_I4_0));  il.Append(il.Create(OpCodes.Stsfld, fldHasSpoolPos));
        il.Append(il.Create(OpCodes.Ldc_I4_3));  il.Append(il.Create(OpCodes.Stsfld, fldPauseFrames));

        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetFalse);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildDriveVirtualCursorMethod(
        TypeReference trBool, TypeDefinition mouseCur,
        FieldDefinition fldEngineMode, FieldDefinition fldHasSpoolPos, FieldDefinition fldActiveSpoolPos,
        MethodReference fnGetTrans, MethodReference fnSetPos,
        MethodDefinition mMcSetCursorPos, FieldDefinition fMcPressed, MethodDefinition mMcUpdateIcon)
    {
        var m = new MethodDefinition(MethodDriveCursor, MethodAttributes.Public | MethodAttributes.Static, trBool);
        m.Parameters.Add(new ParameterDefinition("mc", ParameterAttributes.None, mouseCur));

        var il = m.Body.GetILProcessor();
        var lblRetFalse = il.Create(OpCodes.Ldc_I4_0);

        il.Append(il.Create(OpCodes.Ldsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRetFalse));

        il.Append(il.Create(OpCodes.Ldsfld, fldHasSpoolPos));
        il.Append(il.Create(OpCodes.Brfalse, lblRetFalse));

        // mc.transform.position = PB_ActiveSpoolPos;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Callvirt, fnGetTrans));
        il.Append(il.Create(OpCodes.Ldsfld, fldActiveSpoolPos));
        il.Append(il.Create(OpCodes.Callvirt, fnSetPos));

        // mc.SetCursorPos(PB_ActiveSpoolPos);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldsfld, fldActiveSpoolPos));
        il.Append(il.Create(OpCodes.Callvirt, mMcSetCursorPos));

        // mc.pressed = true; mc.UpdateIcon(); return true;
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fMcPressed));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Callvirt, mMcUpdateIcon));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblRetFalse);
        il.Append(il.Create(OpCodes.Ret));
        return m;
    }

    private static MethodDefinition BuildInEngineStepMethod(
        TypeReference trVoid, TypeReference trInt32, TypeReference trSingle, TypeReference trVec3, TypeReference trString,
        TypeDefinition clsType, TypeDefinition pinSpawn, TypeDefinition instSpawn, TypeDefinition meshGen, TypeDefinition ropePt,
        FieldDefinition fldEngineMode, FieldDefinition fldEngineBudget,
        FieldDefinition fldPendingPoints, FieldDefinition fldPendingSteps, FieldDefinition fldPendingSpools,
        FieldDefinition fldPendingIdx, FieldDefinition fldPendingRoute, FieldDefinition fldPauseFrames,
        FieldDefinition fldTailCount, FieldDefinition fldHasSpoolPos, FieldDefinition fldActiveSpoolPos,
        MethodDefinition mClsGetInst, FieldDefinition fClsGameOver,
        FieldDefinition fRmSelectedRoute, FieldDefinition fRmCurrInst, FieldDefinition fRmRope,
        FieldDefinition fRmStaticIdx, FieldDefinition fRmLastStaticIdx, FieldDefinition fRmMainMeshGen, FieldDefinition fRmMeshGens,
        FieldDefinition fRmHasTouchedPin, FieldDefinition fRmFailed, FieldDefinition fRmWrongPin,
        FieldDefinition fMgStartIdx, FieldDefinition fMgEndIdx, FieldDefinition fMgRopeId,
        FieldDefinition fRpStuck, FieldDefinition fRpPos, FieldDefinition fRpVisPos, FieldDefinition fRpPin,
        MethodDefinition mRmRefreshRope, MethodDefinition mRmRefreshAll, MethodDefinition mRmManageDyn, MethodDefinition mRmGetVisZ,
        MethodDefinition mBuildPoints, MethodDefinition mCloseAnim,
        MethodDefinition mPinSpGetInst, MethodDefinition mPinSpRefresh,
        MethodDefinition mInstSpGetInst, MethodDefinition mInstSpRefresh,
        MethodDefinition mSerToVec3, MethodDefinition mVec3ToSer,
        FieldReference fVec3X, FieldReference fVec3Y, MethodReference fnVec3Ctor3,
        MethodReference fnObjBool, MethodReference fnObjDestroy, MethodReference fnGetGo,
        MethodReference fnRopeClear, MethodReference fnRopeAdd, MethodReference fnRopeCount, MethodReference fnRopeItem, MethodReference fnRopeRemRng,
        MethodReference fnMgListCount, MethodReference fnMgListItem, MethodReference fnMgListRemAt,
        MethodReference fnIntListItem, MethodReference fnVecListItem,
        MethodReference fnDataPath, MethodReference fnPathComb,
        MethodReference fnFileExists, MethodReference fnFileDelete)
    {
        var m = new MethodDefinition(MethodInEngineStep, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vCls      = new VariableDefinition(clsType);
        var vPinSp    = new VariableDefinition(pinSpawn);
        var vInstSp   = new VariableDefinition(instSpawn);
        var vMg       = new VariableDefinition(meshGen);
        var vRp       = new VariableDefinition(ropePt);
        var vBudget   = new VariableDefinition(trInt32);
        var vDone     = new VariableDefinition(trInt32);
        var vTotal    = new VariableDefinition(trInt32);
        var vNewStep  = new VariableDefinition(trInt32);
        var vTailIdx  = new VariableDefinition(trInt32);
        var vMgIdx    = new VariableDefinition(trInt32);
        var vSafeLast = new VariableDefinition(trInt32);
        var vBasePos  = new VariableDefinition(trVec3);
        var vSpoolPos = new VariableDefinition(trVec3);
        var vTailPt   = new VariableDefinition(trVec3);
        var vTailVis  = new VariableDefinition(trVec3);
        var vT        = new VariableDefinition(trSingle);
        var vCmdPath  = new VariableDefinition(trString);

        VariableDefinition[] vars =
        {
            vCls, vPinSp, vInstSp, vMg, vRp, vBudget, vDone, vTotal, vNewStep, vTailIdx, vMgIdx, vSafeLast,
            vBasePos, vSpoolPos, vTailPt, vTailVis, vT, vCmdPath
        };
        foreach (var v in vars)
            m.Body.Variables.Add(v);

        var il = m.Body.GetILProcessor();
        var lblRet      = il.Create(OpCodes.Ret);
        var lblClearCmd = il.Create(OpCodes.Ldc_I4_0);
        var lblRunning  = il.Create(OpCodes.Ldsfld, fldPauseFrames);

        // if (PB_EngineMode <= 0): pulizia pulita (inclusi eventuali chunk dinamici ropeId == -1) se interrotto a metà filo
        il.Append(il.Create(OpCodes.Ldsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bgt, lblRunning));

        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stsfld, fldHasSpoolPos));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingSpools));
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));il.Append(il.Create(OpCodes.Stsfld, fldPendingRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, fldTailCount));

        // Rimuovi e distruggi chunk dinamici temporanei (ropeId == -1)
        var lblAbortMgChk  = il.Create(OpCodes.Ldloc, vMgIdx);
        var lblAbortMgBody = il.Create(OpCodes.Ldarg_0);
        var lblAbortMgNext = il.Create(OpCodes.Ldloc, vMgIdx);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmMeshGens));
        il.Append(il.Create(OpCodes.Callvirt, fnMgListCount));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vMgIdx));
        il.Append(il.Create(OpCodes.Br, lblAbortMgChk));

        il.Append(lblAbortMgBody);
        il.Append(il.Create(OpCodes.Ldfld, fRmMeshGens));
        il.Append(il.Create(OpCodes.Ldloc, vMgIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnMgListItem));
        il.Append(il.Create(OpCodes.Stloc, vMg));
        il.Append(il.Create(OpCodes.Ldloc, vMg));
        il.Append(il.Create(OpCodes.Ldfld, fMgRopeId));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Bne_Un, lblAbortMgNext));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmMeshGens));
        il.Append(il.Create(OpCodes.Ldloc, vMgIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnMgListRemAt));
        il.Append(il.Create(OpCodes.Ldloc, vMg));
        il.Append(il.Create(OpCodes.Callvirt, fnGetGo));
        il.Append(il.Create(OpCodes.Call, fnObjDestroy));

        il.Append(lblAbortMgNext);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vMgIdx));

        il.Append(lblAbortMgChk);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bge, lblAbortMgBody));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmStaticIdx));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmLastStaticIdx));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeClear));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmHasTouchedPin));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmCurrInst));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Call, mRmRefreshAll));
        il.Append(il.Create(OpCodes.Ret));

        // Breve pausa tra un filo e il successivo
        var lblNoPause = il.Create(OpCodes.Call, mClsGetInst);
        il.Append(lblRunning);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblNoPause));
        il.Append(il.Create(OpCodes.Ldsfld, fldPauseFrames));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stsfld, fldPauseFrames));
        il.Append(il.Create(OpCodes.Ret));

        il.Append(lblNoPause);
        il.Append(il.Create(OpCodes.Stloc, vCls));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblRet));

        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsGameOver));
        il.Append(il.Create(OpCodes.Brtrue, lblClearCmd));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblClearCmd));

        // Se PB_PendingPoints == null || PB_PendingRoute != selectedRoute -> costruisci rotta
        var lblHavePoints = il.Create(OpCodes.Ldsfld, fldTailCount);
        var lblBuildNow   = il.Create(OpCodes.Ldarg_0);

        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Brfalse, lblBuildNow));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingRoute));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Beq, lblHavePoints));

        il.Append(lblBuildNow);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Call, mBuildPoints));
        il.Append(il.Create(OpCodes.Brfalse, lblClearCmd));

        il.Append(il.Create(OpCodes.Ldc_I4_0));  il.Append(il.Create(OpCodes.Stsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_0));  il.Append(il.Create(OpCodes.Stsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Stsfld, fldPendingRoute));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeClear));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmStaticIdx));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fRmLastStaticIdx));

        var lblAfterMgInit = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmMainMeshGen));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterMgInit));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmMainMeshGen));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stfld, fMgStartIdx));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmMainMeshGen));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Stfld, fMgEndIdx));

        il.Append(lblAfterMgInit);
        il.Append(il.Create(OpCodes.Call, mRmRefreshRope));

        // 1. Rimuovi la coda temporanea del frame precedente (PB_TailCount punti)
        var lblAfterRemTail = il.Create(OpCodes.Ldsfld, fldPendingPoints);
        il.Append(lblHavePoints);
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblAfterRemTail));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Ldsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Blt, lblAfterRemTail));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Ldsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Ldsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeRemRng));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stsfld, fldTailCount));

        // 2. Avanza PB_EngineBudget punti permanenti questo frame
        il.Append(lblAfterRemTail);
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Stloc, vTotal));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fRmHasTouchedPin));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_R4, -1.0f));
        il.Append(il.Create(OpCodes.Stfld, fRmFailed));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Stfld, fRmWrongPin));

        il.Append(il.Create(OpCodes.Ldsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Stloc, vBudget));
        var lblBudgetMinOk = il.Create(OpCodes.Ldloc, vTotal);
        il.Append(il.Create(OpCodes.Ldloc, vBudget));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Bge, lblBudgetMinOk));
        il.Append(il.Create(OpCodes.Ldc_I4, 32));
        il.Append(il.Create(OpCodes.Stloc, vBudget));

        // Su fili giganti (> 3000 punti): auto-scala budget a max(vBudget, vTotal / 180) (~3s max per filo)
        var lblBudgetOk = il.Create(OpCodes.Ldc_I4_0);
        il.Append(lblBudgetMinOk);
        il.Append(il.Create(OpCodes.Ldc_I4, 3000));
        il.Append(il.Create(OpCodes.Ble, lblBudgetOk));
        il.Append(il.Create(OpCodes.Ldloc, vTotal));
        il.Append(il.Create(OpCodes.Ldc_I4, 180));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Stloc, vSafeLast));
        il.Append(il.Create(OpCodes.Ldloc, vBudget));
        il.Append(il.Create(OpCodes.Ldloc, vSafeLast));
        il.Append(il.Create(OpCodes.Bge, lblBudgetOk));
        il.Append(il.Create(OpCodes.Ldloc, vSafeLast));
        il.Append(il.Create(OpCodes.Stloc, vBudget));

        var lblAnimChk  = il.Create(OpCodes.Ldloc, vDone);
        var lblAnimBody = il.Create(OpCodes.Ldsfld, fldPendingPoints);
        var lblAnimEnd  = il.Create(OpCodes.Ldsfld, fldPendingIdx);

        il.Append(lblBudgetOk);
        il.Append(il.Create(OpCodes.Stloc, vDone));
        il.Append(il.Create(OpCodes.Br, lblAnimChk));

        il.Append(lblAnimBody);
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeItem));
        il.Append(il.Create(OpCodes.Stloc, vRp));

        // Mantieni vRp.pin originale su indice 0 (così ReduceSize chunk 0 non taglia mai!), -1 sui successivi durante animazione
        var lblAddPt = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Brfalse, lblAddPt));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Conv_I2));
        il.Append(il.Create(OpCodes.Stfld, fRpPin));

        il.Append(lblAddPt);
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Ldloc, vRp));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeAdd));

        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stsfld, fldPendingIdx));

        il.Append(il.Create(OpCodes.Ldloc, vDone));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vDone));

        il.Append(lblAnimChk);
        il.Append(il.Create(OpCodes.Ldloc, vBudget));
        il.Append(il.Create(OpCodes.Bge, lblAnimEnd));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldloc, vTotal));
        il.Append(il.Create(OpCodes.Blt, lblAnimBody));

        // 3. Se animazione ancora in corso: spezza in chunk statici da 600 punti (ManageDynamicRopeGenerators)
        // così mainMeshGenerator non supera MAI il limite UInt16 di 65.535 vertici di Unity!
        var lblFinishRoute = il.Create(OpCodes.Ldarg_0);
        il.Append(lblAnimEnd);
        il.Append(il.Create(OpCodes.Ldloc, vTotal));
        il.Append(il.Create(OpCodes.Bge, lblFinishRoute));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Ldc_I4, 16));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stloc, vSafeLast));

        var lblSafeOk = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldloc, vSafeLast));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Bge, lblSafeOk));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Stloc, vSafeLast));

        il.Append(lblSafeOk);
        il.Append(il.Create(OpCodes.Ldloc, vSafeLast));
        il.Append(il.Create(OpCodes.Stfld, fRmLastStaticIdx));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, mRmManageDyn));

        // newStep = PB_PendingSteps[PB_PendingIdx - 1]; se cambia -> aggiorna frecce & colori pioli live!
        var lblAfterStepRefresh = il.Create(OpCodes.Ldsfld, fldPendingSpools);
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblRet));

        il.Append(il.Create(OpCodes.Ldsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Callvirt, fnIntListItem));
        il.Append(il.Create(OpCodes.Stloc, vNewStep));

        il.Append(il.Create(OpCodes.Ldloc, vNewStep));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmCurrInst));
        il.Append(il.Create(OpCodes.Beq, lblAfterStepRefresh));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vNewStep));
        il.Append(il.Create(OpCodes.Stfld, fRmCurrInst));

        var lblTryInstSp = il.Create(OpCodes.Call, mInstSpGetInst);
        il.Append(il.Create(OpCodes.Call, mPinSpGetInst));
        il.Append(il.Create(OpCodes.Stloc, vPinSp));
        il.Append(il.Create(OpCodes.Ldloc, vPinSp));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblTryInstSp));
        il.Append(il.Create(OpCodes.Ldloc, vPinSp));
        il.Append(il.Create(OpCodes.Callvirt, mPinSpRefresh));

        il.Append(lblTryInstSp);
        il.Append(il.Create(OpCodes.Stloc, vInstSp));
        il.Append(il.Create(OpCodes.Ldloc, vInstSp));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterStepRefresh));
        il.Append(il.Create(OpCodes.Ldloc, vInstSp));
        il.Append(il.Create(OpCodes.Callvirt, mInstSpRefresh));

        // 4. Aggiorna posizione rocchetto orbitante (PB_ActiveSpoolPos) + aggiungi 6 punti di coda tesa verso il rocchetto!
        il.Append(lblAfterStepRefresh);
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Callvirt, fnVecListItem));
        il.Append(il.Create(OpCodes.Stloc, vSpoolPos));

        il.Append(il.Create(OpCodes.Ldloc, vSpoolPos));
        il.Append(il.Create(OpCodes.Stsfld, fldActiveSpoolPos));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stsfld, fldHasSpoolPos));

        // basePos = (Vector3)PB_PendingPoints[PB_PendingIdx - 1].pos
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeItem));
        il.Append(il.Create(OpCodes.Stloc, vRp));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldfld, fRpPos));
        il.Append(il.Create(OpCodes.Call, mSerToVec3));
        il.Append(il.Create(OpCodes.Stloc, vBasePos));

        // for (vTailIdx = 1; vTailIdx <= 6; vTailIdx++)
        var lblTailChk  = il.Create(OpCodes.Ldloc, vTailIdx);
        var lblTailBody = il.Create(OpCodes.Ldloc, vTailIdx);
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stloc, vTailIdx));
        il.Append(il.Create(OpCodes.Br, lblTailChk));

        il.Append(lblTailBody);
        il.Append(il.Create(OpCodes.Conv_R4));
        il.Append(il.Create(OpCodes.Ldc_R4, 6.0f));
        il.Append(il.Create(OpCodes.Div));
        il.Append(il.Create(OpCodes.Stloc, vT));

        // vTailPt = new Vector3(basePos.x + (spoolPos.x - basePos.x)*t, basePos.y + (spoolPos.y - basePos.y)*t, 0f)
        il.Append(il.Create(OpCodes.Ldloca, vBasePos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3X));
        il.Append(il.Create(OpCodes.Ldloca, vSpoolPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3X));
        il.Append(il.Create(OpCodes.Ldloca, vBasePos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3X));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Ldloc, vT));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));

        il.Append(il.Create(OpCodes.Ldloca, vBasePos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3Y));
        il.Append(il.Create(OpCodes.Ldloca, vSpoolPos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3Y));
        il.Append(il.Create(OpCodes.Ldloca, vBasePos));
        il.Append(il.Create(OpCodes.Ldfld, fVec3Y));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Ldloc, vT));
        il.Append(il.Create(OpCodes.Mul));
        il.Append(il.Create(OpCodes.Add));

        il.Append(il.Create(OpCodes.Ldc_R4, 0.0f));
        il.Append(il.Create(OpCodes.Newobj, fnVec3Ctor3));
        il.Append(il.Create(OpCodes.Stloc, vTailPt));

        // vTailVis = this.GetVisualZPos(vTailPt, this.rope.Count)
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldloc, vTailPt));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeCount));
        il.Append(il.Create(OpCodes.Call, mRmGetVisZ));
        il.Append(il.Create(OpCodes.Stloc, vTailVis));

        // Append tail point
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Initobj, ropePt));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Stfld, fRpStuck));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldloc, vTailPt));
        il.Append(il.Create(OpCodes.Call, mVec3ToSer));
        il.Append(il.Create(OpCodes.Stfld, fRpPos));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldloc, vTailVis));
        il.Append(il.Create(OpCodes.Call, mVec3ToSer));
        il.Append(il.Create(OpCodes.Stfld, fRpVisPos));
        il.Append(il.Create(OpCodes.Ldloca, vRp));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Conv_I2));
        il.Append(il.Create(OpCodes.Stfld, fRpPin));

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmRope));
        il.Append(il.Create(OpCodes.Ldloc, vRp));
        il.Append(il.Create(OpCodes.Callvirt, fnRopeAdd));

        il.Append(il.Create(OpCodes.Ldloc, vTailIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vTailIdx));

        il.Append(lblTailChk);
        il.Append(il.Create(OpCodes.Ldc_I4_6));
        il.Append(il.Create(OpCodes.Ble, lblTailBody));

        il.Append(il.Create(OpCodes.Ldc_I4_6));
        il.Append(il.Create(OpCodes.Stsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Ret));

        // 5. Filo completato -> chiudi nativamente con tutti i nodi reali!
        il.Append(lblFinishRoute);
        il.Append(il.Create(OpCodes.Call, mCloseAnim));
        il.Append(il.Create(OpCodes.Brfalse, lblClearCmd));

        il.Append(il.Create(OpCodes.Ldsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Beq, lblClearCmd));
        il.Append(il.Create(OpCodes.Ldloc, vCls));
        il.Append(il.Create(OpCodes.Ldfld, fClsGameOver));
        il.Append(il.Create(OpCodes.Brtrue, lblClearCmd));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldfld, fRmSelectedRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Blt, lblClearCmd));
        il.Append(il.Create(OpCodes.Ret));

        // Pulisci comando pb_engine.cmd
        il.Append(lblClearCmd);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingPoints));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingSteps));
        il.Append(il.Create(OpCodes.Ldnull));   il.Append(il.Create(OpCodes.Stsfld, fldPendingSpools));
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, fldPendingIdx));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));il.Append(il.Create(OpCodes.Stsfld, fldPendingRoute));
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, fldTailCount));
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stsfld, fldHasSpoolPos));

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
        FieldDefinition fldNoErrors, FieldDefinition fldTick, FieldDefinition fldEngineMode,
        FieldDefinition fldEngineBudget, FieldDefinition fldLastSeasonal,
        FieldDefinition fRmFailed, FieldDefinition fRmWrongPin, FieldDefinition fRmGiveAngle,
        MethodReference fnDataPath, MethodReference fnPathComb,
        MethodReference fnFileExists, MethodReference fnFileDelete,
        MethodReference fnFileRead, MethodReference fnStrTrim, MethodReference fnIntParse,
        MethodReference fnSetRunBg, MethodReference fnObjBool,
        MethodDefinition mExportState, MethodDefinition mFocusPin,
        MethodDefinition mReadSeasonal, MethodDefinition mEvtGetInst, MethodDefinition mEvtFind)
    {
        var m = new MethodDefinition(MethodSyncFlags, MethodAttributes.Public, trVoid);
        m.Body.InitLocals = true;
        var vManaged  = new VariableDefinition(trString);
        var vPath     = new VariableDefinition(trString);
        var vSyncReq  = new VariableDefinition(trBool);
        var vParsed   = new VariableDefinition(trInt32);
        var vSeasonal = new VariableDefinition(trInt32);
        var vEvtMgr   = new VariableDefinition(eventMgr);
        m.Body.Variables.Add(vManaged);
        m.Body.Variables.Add(vPath);
        m.Body.Variables.Add(vSyncReq);
        m.Body.Variables.Add(vParsed);
        m.Body.Variables.Add(vSeasonal);
        m.Body.Variables.Add(vEvtMgr);

        var il = m.Body.GetILProcessor();
        var lblRet = il.Create(OpCodes.Ret);

        il.Append(il.Create(OpCodes.Ldsfld, fldTick));
        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stsfld, fldTick));

        var lblAfterNoErrFrame = il.Create(OpCodes.Call, fnDataPath);
        il.Append(il.Create(OpCodes.Ldsfld, fldNoErrors));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterNoErrFrame));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_R4, -1.0f));
        il.Append(il.Create(OpCodes.Stfld, fRmFailed));
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldc_I4_M1));
        il.Append(il.Create(OpCodes.Stfld, fRmWrongPin));

        il.Append(lblAfterNoErrFrame);
        il.Append(il.Create(OpCodes.Ldstr, "Managed"));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vManaged));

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
        il.Append(il.Create(OpCodes.Call, mFocusPin));
        il.Append(lblAfterFocus);

        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FlagFileSyncReq));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Stloc, vSyncReq));

        var lblDoFull = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vSyncReq));
        il.Append(il.Create(OpCodes.Brtrue, lblDoFull));
        il.Append(il.Create(OpCodes.Ldsfld, fldTick));
        il.Append(il.Create(OpCodes.Ldc_I4, 10));
        il.Append(il.Create(OpCodes.Rem));
        il.Append(il.Create(OpCodes.Brtrue, lblRet));

        il.Append(lblDoFull);
        var lblAfterDelSync = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Ldloc, vSyncReq));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterDelSync));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileDelete));
        il.Append(lblAfterDelSync);

        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, FlagFileNoErrors));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Stsfld, fldNoErrors));

        var lblAngleNormal = il.Create(OpCodes.Ldc_R4, 25.0f);
        var lblAngleStore  = il.Create(OpCodes.Stfld, fRmGiveAngle);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Ldsfld, fldNoErrors));
        il.Append(il.Create(OpCodes.Brfalse, lblAngleNormal));
        il.Append(il.Create(OpCodes.Ldc_R4, 90.0f));
        il.Append(il.Create(OpCodes.Br, lblAngleStore));
        il.Append(lblAngleNormal);
        il.Append(lblAngleStore);

        var lblAfterSeason = il.Create(OpCodes.Nop);
        il.Append(il.Create(OpCodes.Call, mReadSeasonal));
        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Add));
        il.Append(il.Create(OpCodes.Stloc, vSeasonal));

        il.Append(il.Create(OpCodes.Ldloc, vSeasonal));
        il.Append(il.Create(OpCodes.Ldsfld, fldLastSeasonal));
        il.Append(il.Create(OpCodes.Beq, lblAfterSeason));

        il.Append(il.Create(OpCodes.Ldloc, vSeasonal));
        il.Append(il.Create(OpCodes.Stsfld, fldLastSeasonal));
        il.Append(il.Create(OpCodes.Call, mEvtGetInst));
        il.Append(il.Create(OpCodes.Stloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Ldloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Call, fnObjBool));
        il.Append(il.Create(OpCodes.Brfalse, lblAfterSeason));
        il.Append(il.Create(OpCodes.Ldloc, vEvtMgr));
        il.Append(il.Create(OpCodes.Callvirt, mEvtFind));
        il.Append(lblAfterSeason);

        var lblNoCmd    = il.Create(OpCodes.Ldc_I4_0);
        var lblAfterCmd = il.Create(OpCodes.Nop);

        il.Append(il.Create(OpCodes.Ldloc, vManaged));
        il.Append(il.Create(OpCodes.Ldstr, EngineCmdFileName));
        il.Append(il.Create(OpCodes.Call, fnPathComb));
        il.Append(il.Create(OpCodes.Stloc, vPath));
        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileExists));
        il.Append(il.Create(OpCodes.Brfalse, lblNoCmd));

        il.Append(il.Create(OpCodes.Ldloc, vPath));
        il.Append(il.Create(OpCodes.Call, fnFileRead));
        il.Append(il.Create(OpCodes.Callvirt, fnStrTrim));
        il.Append(il.Create(OpCodes.Ldloca, vParsed));
        il.Append(il.Create(OpCodes.Call, fnIntParse));
        il.Append(il.Create(OpCodes.Brfalse, lblNoCmd));

        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4_0));
        il.Append(il.Create(OpCodes.Ble, lblNoCmd));

        il.Append(il.Create(OpCodes.Ldc_I4_1));
        il.Append(il.Create(OpCodes.Call, fnSetRunBg));

        var lblCmdAll = il.Create(OpCodes.Ldc_I4_1);
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, 1_000_000));
        il.Append(il.Create(OpCodes.Blt, lblCmdAll));

        il.Append(il.Create(OpCodes.Ldc_I4_2));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Ldc_I4, 1_000_000));
        il.Append(il.Create(OpCodes.Sub));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Br, lblAfterCmd));

        il.Append(lblCmdAll);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(il.Create(OpCodes.Ldloc, vParsed));
        il.Append(il.Create(OpCodes.Stsfld, fldEngineBudget));
        il.Append(il.Create(OpCodes.Br, lblAfterCmd));

        il.Append(lblNoCmd);
        il.Append(il.Create(OpCodes.Stsfld, fldEngineMode));
        il.Append(lblAfterCmd);

        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, mExportState));

        il.Append(lblRet);
        return m;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // HELPER MONO.CECIL
    // ═══════════════════════════════════════════════════════════════════════════

    private static bool HasAnyPixelBotHook(string dllPath)
    {
        if (!File.Exists(dllPath))
            return false;

        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(dllPath);
            TypeDefinition? rm = asm.MainModule.GetType("RopeManager");
            return rm != null && rm.Fields.Any(f => f.Name.StartsWith("PB_", StringComparison.Ordinal));
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureInternalAccess(FieldDefinition field)
    {
        if (field.IsPrivate || field.IsFamily || field.IsFamilyAndAssembly)
        {
            field.IsPrivate = false;
            field.IsAssembly = true;
        }
    }

    private static void EnsureInternalAccess(MethodDefinition method)
    {
        if (method.IsPrivate || method.IsFamily || method.IsFamilyAndAssembly)
        {
            method.IsPrivate = false;
            method.IsAssembly = true;
        }
    }

    private static void EnsureInternalAccess(TypeDefinition type)
    {
        if (type.IsNestedPrivate || type.IsNestedFamily || type.IsNestedFamilyAndAssembly)
        {
            type.IsNestedPrivate = false;
            type.IsNestedAssembly = true;
        }
    }

    private static MethodReference MakeGenericMethodRef(ModuleDefinition mod, GenericInstanceType genericType, MethodDefinition methodDef)
    {
        var mr = new MethodReference(methodDef.Name, methodDef.ReturnType, genericType)
        {
            HasThis = methodDef.HasThis,
            ExplicitThis = methodDef.ExplicitThis,
            CallingConvention = methodDef.CallingConvention
        };
        foreach (var p in methodDef.Parameters)
            mr.Parameters.Add(new ParameterDefinition(p.ParameterType));
        return mod.ImportReference(mr);
    }

    private static void ExpandShortBranches(MethodBody body)
    {
        foreach (var instr in body.Instructions)
        {
            if (instr.OpCode == OpCodes.Br_S)           instr.OpCode = OpCodes.Br;
            else if (instr.OpCode == OpCodes.Brfalse_S) instr.OpCode = OpCodes.Brfalse;
            else if (instr.OpCode == OpCodes.Brtrue_S)  instr.OpCode = OpCodes.Brtrue;
            else if (instr.OpCode == OpCodes.Beq_S)     instr.OpCode = OpCodes.Beq;
            else if (instr.OpCode == OpCodes.Bge_S)     instr.OpCode = OpCodes.Bge;
            else if (instr.OpCode == OpCodes.Bge_Un_S)  instr.OpCode = OpCodes.Bge_Un;
            else if (instr.OpCode == OpCodes.Bgt_S)     instr.OpCode = OpCodes.Bgt;
            else if (instr.OpCode == OpCodes.Bgt_Un_S)  instr.OpCode = OpCodes.Bgt_Un;
            else if (instr.OpCode == OpCodes.Ble_S)     instr.OpCode = OpCodes.Ble;
            else if (instr.OpCode == OpCodes.Ble_Un_S)  instr.OpCode = OpCodes.Ble_Un;
            else if (instr.OpCode == OpCodes.Blt_S)     instr.OpCode = OpCodes.Blt;
            else if (instr.OpCode == OpCodes.Blt_Un_S)  instr.OpCode = OpCodes.Blt_Un;
            else if (instr.OpCode == OpCodes.Bne_Un_S)  instr.OpCode = OpCodes.Bne_Un;
            else if (instr.OpCode == OpCodes.Leave_S)   instr.OpCode = OpCodes.Leave;
        }
    }
}
