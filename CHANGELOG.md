# Changelog

Tutte le modifiche rilevanti a **PixelBot** sono documentate in questo file e approfondite singolarmente nella cartella [`docs/releases/`](docs/releases/).
Il progetto utilizza lo schema di versionamento **`YY.MINOR.PATCH`** (`ANNO.VERSIONE.BUGFIX`), preceduto dalle release **`Alpha`** e **`Beta`**.

---

## [26.6.0] - 2026-12-01 — [Scheda Completa](docs/releases/v26.6.0.md)

### Added
- **Migrazione completa dello stack a C# (.NET Windows Forms + Win32 Native API)**: applicazione compilata in codice nativo x64 (`PixelBot.csproj`, `src/Program.cs`, `src/MainForm.cs`, `src/NativeMethods.cs`, `src/AppConfig.cs`).
- **Motore di Computer Vision Morfologico (`src/VisionEngine.cs`)**:
  - Cattura frame ultraveloce tramite `Bitmap.LockBits` (`~2 ms`).
  - **Connected-Component Labeling (Flood-Fill BFS)** + filtraggio densità locale per eliminare tutti i fiocchi di neve dell'evento invernale (anche a contatto col bordo del disegno) ed escludere l'HUD (`11%`, barra palette, pupazzo di neve).
  - **Estrazione Silhouette 2D Adattiva (`DrawableMask[r, c]`)**: campionamento `3×3` (9 punti interni per cella) per adattarsi a qualsiasi forma irregolare (es. sagoma di un cane con orecchie/zampe, personaggi, buchi interni, isole) generando segmenti orizzontali (`RowSegments[r]`) e verticali (`ColSegments[c]`).
- **Temporizzazione Hardware al Microsecondo e Segment-Edge Dwell (`src/BotEngine.cs`)**:
  - Scorrimento mouse basato su `Stopwatch.GetTimestamp()` (`QueryPerformanceCounter`) e `timeBeginPeriod(1)` con sosta chirurgica sul primo e ultimo pixel di ogni segmento della sagoma.
- **Verifica Visiva Closed-Loop della Palette e Recupero Automatico Pixel Mancati**:
  - Confronta l'impronta visiva del primo slot della barra palette (`CapturePaletteSlot1Fingerprint`) prima e dopo ogni passata e individua eventuali celle bianche intatte (`FindUntouchedBrightCells`).
  - Se un colore non risulta completato al 100% dopo la passata orizzontale, esegue automaticamente una **passata verticale ortogonale di recupero (`ExecuteVerticalSegmentsPass`)** lungo i `ColSegments[c]`.
- **Cartella documentazione `docs/`**: aggiunti `docs/OVERVIEW.md`, `docs/ARCHITECTURE.md` e un documento `.md` dedicato per tutte le 12 release in `docs/releases/`.

---

## [26.5.0] - 2026-12-01 — [Scheda Completa](docs/releases/v26.5.0.md)

### Added
- Cattura GDI in RAM (`BitBlt` + `GetDIBits`), rimozione calibrazione manuale in favore della sola AutoCalibrazione con filtro anti-neve, geometria centro-cella e Auto-Hide automatico della GUI sul gioco.

---

## [26.4.0] - 2026-05-20 *(ex v1.7.0)* — [Scheda Completa](docs/releases/v26.4.0.md)

### Added
- Smart skip celle non disegnabili, supporto fullscreen per AutoCalibra e nuova UI compatta a 3 tab.

---

## [26.3.0] - 2026-05-19 *(ex v1.6.0)* — [Scheda Completa](docs/releases/v26.3.0.md)

### Added
- Autocalibrazione automatica dei 4 bordi del canvas (`F5`) e hotkey personalizzabile `HK_Auto`.

---

## [26.2.0] - 2026-05-19 *(ex v1.5.0)* — [Scheda Completa](docs/releases/v26.2.0.md)

### Added
- Coordinate calibrate visibili in tempo reale nella GUI e barra di avanzamento `Progress`.

---

## [26.1.3] - 2026-05-18 *(ex v1.4.0)* — [Scheda Completa](docs/releases/v26.1.3.md)

### Fixed
- Bordi dinamici su griglie piccole, Ciclo 3 (`TOP`/`BOTTOM`), protezione `try/finally` su `IsWaiting` e sanitizzazione input griglia.

---

## [26.1.2] - 2026-05-18 *(ex v1.3.2)* — [Scheda Completa](docs/releases/v26.1.2.md)

### Changed
- Ristrutturazione modulare del codice sorgente in `src/` e fix sintassi AHK v2.

---

## [26.1.1] - 2026-05-18 *(ex v1.3.1)* — [Scheda Completa](docs/releases/v26.1.1.md)

### Fixed
- Chiusura matematica esatta su `Y_Max`/`X_Max` e ottimizzazione Ciclo 2 (4×4 colonne di bordo).

---

## [26.1.0] - 2026-05-18 *(ex v1.3.0)* — [Scheda Completa](docs/releases/v26.1.0.md)

### Changed
- Prima Release Stabile: menu a tendina moltiplicatori di velocità (`0.50x` → `3.0x`) e protezione retrocompatibilità file `.ini`.

---

## [0.3.0-beta] - 2026-05-18 *(ex v1.2.0)* — [Scheda Completa](docs/releases/v0.3.0-beta.md)

### Added
- Installer ufficiale Inno Setup 6, icona personalizzata `PixelBot.ico` e timeout di sicurezza 10s.

---

## [0.2.0-beta] - 2026-05-18 *(ex v1.1.0)* — [Scheda Completa](docs/releases/v0.2.0-beta.md)

### Added
- Prima interfaccia grafica (GUI), persistenza su `PixelBot_Settings.ini` e algoritmo cross-hatching a doppio ciclo.

---

## [0.1.0-alpha] - 2026-05-18 *(ex v1.0.0)* — [Scheda Completa](docs/releases/v0.1.0-alpha.md)

### Added
- Prototipo iniziale monoblocco di PixelBot.
