# Architettura Tecnica di PixelBot (`ARCHITECTURE.md`)

A partire dalla **`v26.4.6`**, **PixelBot** adotta una **Clean Layered Architecture a 4 strati + MVP (Model–View–Presenter)** in **C# (.NET 10 Windows Forms, x64)**, con **Composition Root** esplicito in `src/Program.cs`.

---

## 1. Alberatura e Separazione delle Responsabilità

```text
src/
├── Program.cs                              — Composition Root (wiring delle dipendenze)
│
├── Core/                                   — Modelli puri e interfacce/contratti
│   ├── Models/
│   │   ├── AppSettings.cs                  — Impostazioni utente, velocità e parsing scorciatoie
│   │   ├── LiveGameState.cs                — Telemetria Unity + inversione proiezione CastRay
│   │   └── ModStates.cs                    — Stato toggle No-Errori / Evidenziatore
│   └── Interfaces/
│       ├── IBotEngine.cs
│       ├── IConfigStore.cs
│       ├── IGameModService.cs
│       ├── IInputService.cs
│       ├── IModMenuView.cs                 — Contratto MVP verso la View
│       └── ISoundService.cs
│
├── Application/                            — Logica applicativa e coordinamento
│   ├── Bot/
│   │   └── TargetedBotEngine.cs            — Motore Sniper mirato (segmenti contigui per riga)
│   └── Presenters/
│       └── ModMenuPresenter.cs             — Orchestratore MVP (UI, hotkey, telemetria, mod, bot)
│
├── Infrastructure/                         — Integrazioni SO, disco, audio e patching IL
│   ├── Audio/
│   │   └── SoftSoundService.cs             — Sintesi WAV sinusoidale morbida in RAM
│   ├── Config/
│   │   └── IniConfigStore.cs               — Persistenza su PixelBot_Settings.ini
│   ├── Modding/
│   │   ├── SteamGameLocator.cs             — Individuazione cartella Managed di Steam
│   │   ├── GameStateIpcBridge.cs           — Scambio flag mod e lettura pb_state.txt
│   │   ├── AssemblyIlPatcher.cs            — Patcher Mono.Cecil Hook v3.1 su ClickTest
│   │   └── GameModService.cs               — Facciata unica (IGameModService)
│   └── Platform/
│       ├── Win32Native.cs                  — Firme P/Invoke Win32
│       ├── Win32InputService.cs            — SendInput hardware, finestre, timer QPC
│       ├── GlobalKeyboardHook.cs           — Hook WH_KEYBOARD_LL contesto-sicuro
│       └── SingleInstanceService.cs        — Mutex + EventWaitHandle wakeup
│
└── Presentation/                           — UI Windows Forms pura
    ├── Theme/
    │   └── ModTheme.cs                     — Palette a 3 colori + renderer menu
    ├── Controls/
    │   ├── ModCardPanel.cs
    │   ├── ModToggleRow.cs
    │   ├── ModButton.cs
    │   ├── ModTabButton.cs
    │   ├── ModProgressBar.cs
    │   └── DarkDropdown.cs
    ├── Tray/
    │   └── TrayIconController.cs           — System Tray NotifyIcon + menu contestuale
    └── Views/
        └── MainForm.cs                     — View pura MVP (implementa IModMenuView)
```

---

## 2. Flusso delle Dipendenze (Clean + MVP)

```mermaid
flowchart TD
    Program["Program.cs (Composition Root)"]
    View["Presentation: MainForm (IModMenuView)"]
    Presenter["Application: ModMenuPresenter"]
    Bot["Application: TargetedBotEngine (IBotEngine)"]
    Core["Core: Models & Interfaces"]
    Infra["Infrastructure: Modding / Platform / Audio / Config"]

    Program --> View
    Program --> Presenter
    Program --> Bot
    Program --> Infra
    View -.-> Core
    Presenter --> Core
    Bot --> Core
    Infra -.-> Core
```

* **`Core`** non dipende da nessun altro strato.
* **`Application`** (`ModMenuPresenter`, `TargetedBotEngine`) dipende dalle interfacce di **`Core`**, mai direttamente dai controlli WinForms o dal patching Mono.Cecil.
* **`Presentation`** (`MainForm`) espone eventi puri (`StartStopRequested`, `ToggleNoErrorsRequested`, ...) e metodi di aggiornamento stato (`SetTelemetry`, `SetModStates`, `SetProgress`), lasciando tutta la logica al `ModMenuPresenter`.
* **`Infrastructure`** isola completamente Win32 (`Win32Native`, `Win32InputService`, `GlobalKeyboardHook`), audio WAV (`SoftSoundService`), persistenza INI (`IniConfigStore`) e modding IL (`AssemblyIlPatcher`, `GameStateIpcBridge`, `SteamGameLocator`).

---

## 3. Motore Sniper Mirato & Bridge Unity (`TargetedBotEngine` + `Modding/`)

1. **`AssemblyIlPatcher`** installa silenziosamente (a gioco chiuso, mai terminando `ColoringPixels.exe`) l'Hook `v3.1` su `ClickTest` in `Assembly-CSharp.dll`.
2. **`GameStateIpcBridge`** legge `pb_state.txt` esportato da Unity con i parametri della camera (`GridLayout.CellToWorld` + `Camera.main.WorldToScreenPoint`) e l'elenco delle sole celle ancora vuote del numero selezionato.
3. **`LiveGameState.GetExactScreenPoint`** inverte matematicamente `ClickTest::CastRay` ottenendo il centro esatto in pixel Windows di ogni quadrato su qualsiasi zoom, pan o DPI.
4. **`TargetedBotEngine`** raggruppa le celle del colore attivo in micro-segmenti orizzontali contigui (`RowRun`), trascinando con `SendInput` hardware + `QueryPerformanceCounter` e saltando ogni pixel di colore diverso (zero onde a vuoto).
