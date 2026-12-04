# Changelog

Tutte le modifiche rilevanti a **PixelBot** sono documentate in questo file e approfondite singolarmente nella cartella [`docs/releases/`](docs/releases/).

Il progetto adotta lo schema di versionamento **`YY.MAJOR.PATCH`** (`ANNO.MODIFICA_GROSSA.MODIFICA_PICCOLA_O_BUGFIX`):
- **`26.X.0`**: Nuove funzionalità principali o cambi architetturali importanti.
- **`26.X.Y`**: Perfezionamenti, miglioramenti di precisione, UI/UX o correzioni di bug della serie `26.X`.

---

## [26.7.3] - 2026-12-04 — [Scheda Completa](docs/releases/v26.7.3.md)

### Added & Changed
- **Evidenziatore Adattivo a Base Grigia in Tempo Reale su *Coloring Pixels* e *Coloring Voxels* (`PB_HookV48`, `PB_VoxelHookV6`, 17/17 metodi IL verificati ciascuno)**:
  - Sostituito l'ultimo quadratino (*Anteprima*) con la nuova modalità **Adattivo (`◈`)**: di base evidenzia in **grigio neutro**, e cambia colore automaticamente in tempo reale **solo** quando un vicino già colorato a diretto contatto visibile è neutro/poco saturo (`sat < 0.22–0.24`, es. bianco/grigio/argento, incluso il reale fattore `0.75×` di `tileDone` su Pixels) e vicino al grigio (`< 0.75`), evitando falsi cambi colore su colori vividi o voxel nascosti sotto il layer attivo.
  - Aggiornamento istantaneo in tempo reale (`PB_RefreshAdaptiveNeighbors` in `ClickTest::SetSingleCell` e `Builder::SelectCube`) non appena un pixel o voxel adiacente viene colorato, con pool statico di `Material` su Unity 3D (zero leak GPU).
- **UI Selettore Evidenziatore (`HighlightColorPicker.cs`, `GameModService.cs`, `MainForm.cs`)**: nuova icona adattiva a 4 quadranti vividi + rombo contrasto `◈`, stato live `Evidenzia: Adattivo` e tooltip aggiornati.

---

## [26.7.2] - 2026-12-03 — [Scheda Completa](docs/releases/v26.7.2.md)

### Changed & Improved
- **Pulizia Mirata dei 3 Mod Menu (`MainForm.cs`, `IModMenuView.cs`, `ModMenuPresenter.cs`)**:
  - **Coloring Pixels**: rimosso `⚡ COLORE`; restano **`▶ AVVIA BOT`** (largo pieno), **`◎ TROVA PIXEL`** e le 4 mod (`No-Errori`, `Evidenziatore`, `Pennello`, `Evento`).
  - **Coloring Voxels**: rimossi `⚡ COLORE` e `No-Errori` (già nativo nel gioco); restano **`▶ AVVIA BOT`**, **`◎ TROVA VOXEL`** e le 3 mod (`Evidenziatore`, `Pennello`, `Evento`) con finestra compatta (`574px`).
  - **WooLoop**: rimossi `⚡ FILO`, `◎ TROVA PIOLO` e `No-Errori`; restano solo **`▶ AVVIA BOT`** ed **`Evento`** con finestra ultra-compatta (`436px`).
- **Auto-Detect & Presentazione Automatica Davanti al Gioco (`ModMenuPresenter.cs`, `GameModService.cs`)**: all'avvio o appena apri uno dei 3 giochi, PixelBot seleziona automaticamente il relativo Mod Menu e porta la finestra davanti al gioco (mantenendo sempre libero il cambio manuale dal selettore `GIOCO`).
- **Fix Anti-Crash dopo Aggiornamenti Steam (`AssemblyIlPatcher.cs`, `VoxelsIlPatcher.cs`, `WooLoopIlPatcher.cs`)**: aggiunta verifica `HasAnyPixelBotHook` così che quando Steam aggiorna *Coloring Pixels*, *Coloring Voxels* o *WooLoop*, PixelBot aggiorni sempre `Assembly-CSharp_PixelBot_Clean.dll` dalla nuova DLL di Steam invece di ripristinare un vecchio backup.

---

## [26.7.1] - 2026-12-03 — [Scheda Completa](docs/releases/v26.7.1.md)

### Added & Fixed
- **Fix Animazione su Livelli Giganti *WooLoop* (`PB_WooLoopHookV5`, 14/14 metodi IL verificati)**: integrazione di `ManageDynamicRopeGenerators()` durante l'animazione live (chunk statici da 600 punti per non superare mai il limite Unity `UInt16` di 65.535 vertici), auto-scaling su fili > 3000 punti e pulizia pulita dei chunk temporanei in caso di stop manuale.
- **Stile UI/UX Dedicato *WooLoop* (`UiVisualStyle.WoolLoop`)**: nuova palette *Warm Wool Loom* (Noce Scuro + Lana Corallo), card arrotondate con 4 micro-pioli metallici negli angoli, toggle con mini-gomitolo e rocchetto circolare, barra avanzamento a filo intrecciato, badge `(i)` rotondi, icona gomitolo dedicata accanto a `MOD WOOLOOP` e finestra compatta (`514px`) senza spazi vuoti.

---

## [26.7.0] - 2026-12-02 — [Scheda Completa](docs/releases/v26.7.0.md)

### Added & Changed
- **Major #7 — Supporto Completo a *WooLoop* & 3° Mod Menu Dedicato**:
  - Nuovo patcher IL dedicato **`WooLoopIlPatcher.cs` (`PB_WooLoopHookV4`, 14/14 metodi verificati su stack IL e visibilità cross-class)** per *WooLoop* (Unity Mono): Motore In-Engine animato realistico con coda tesa del filo + rocchetto in-game che orbita attorno a ogni pallina seguendo e illuminando live le frecce istruzioni, tangenti esatte su `pin.position + levelData.offset` (`R = 0.55f`, passo `0.10f`), nodi 360° su piolo iniziale/finale (zero glitch `ReduceSize`), `⚡ FILO`, `◎ TROVA PIOLO`, `No-Errori` live, telemetria automatica (`FILI / PIOLI / PASSI`) ed `Evento` stagionale/anti-neve live.
  - Velocità adattiva visiva bilanciata su tutti e 3 i giochi (*Coloring Pixels*, *Coloring Voxels*, *WooLoop*) così da vedere fluidamente il procedimento senza completamenti istantanei.
  - Selettore **`GIOCO`** esteso ai 3 giochi (*Coloring Pixels*, *Coloring Voxels*, *WooLoop*) con 3° pannello dedicato **`MOD WOOLOOP`** e pre-installazione silenziosa multi-gioco.

---

## [26.6.2] - 2026-12-02 — [Scheda Completa](docs/releases/v26.6.2.md)

### Added & Changed
- **Evidenziatore a Quadratini Colore + Colori Rari ad Alto Contrasto (`HighlightColorPicker.cs`, `PB_HookV45`, `PB_VoxelHookV3`)**: sostituiti toggle e dropdown con 7 quadratini visivi (`×` trasparente spento, Grigio, Ciano Elettrico, Magenta Neon, Lime Acido, Viola UV, Anteprima `✦`) funzionanti live sia su *Coloring Pixels* sia su *Coloring Voxels*.
- **Selettori Visivi a Icone per Pennello ed Eventi (`BrushIconPicker.cs`, `EventIconPicker.cs`)**: icone griglia `1×1 / 3×3 / 5×5` per il pennello e icone pixel-art dirette per tutti gli eventi stagionali + Anti-Neve (`⊘`).
- **Icone `(i)` & Tooltip Scuri Custom (`ModToolTip.cs`, `MainForm.cs`)**: brevi descrizioni in tema scuro al passaggio del cursore su ogni controllo e badge `(i)`.

---

## [26.6.1] - 2026-12-02 — [Scheda Completa](docs/releases/v26.6.1.md)

### Added & Changed
- **UI/UX Dinamica per Gioco, Stile 3D *Coloring Voxels* & Icona Generica (`ModTheme.cs`, `Presentation/Controls/*`, `MainForm.cs`, `assets/PixelBot.ico`)**:
  - Nuova icona generica multi-gioco (4 quadranti craft + fulmine mod) fissa nell'header dell'app e icone dedicate (Griglia 2D / Cubo 3D isometrico) posizionate dentro i rispettivi Mod Menu.
  - Cambiando il gioco dal selettore **`GIOCO`** in alto, l'intera UI/UX cambia istantaneamente tra stile 2D Dark Craft + Oro Libro (*Coloring Pixels*) e stile 3D **Pietra Grafite + Smeraldo Voxel** (*Coloring Voxels*) con blocchi estrusi 3D, toggle con mini-cubi, barra avanzamento a blocchi segmentati e layout azioni 3D dedicato.

---

## [26.6.0] - 2026-12-02 — [Scheda Completa](docs/releases/v26.6.0.md)

### Added & Changed
- **Major #6 — Supporto Multi-Gioco 2D + 3D (*Coloring Pixels* & *Coloring Voxels*)**:
  - Nuovo patcher IL dedicato **`VoxelsIlPatcher.cs` (`PB_VoxelHookV2`, 13/13 metodi verificati su stack IL e visibilità cross-class)** per *Coloring Voxels* (Unity Mono 3D) con tutte le funzioni del Mod Menu: Motore In-Engine 3D a mouse libero e auto-layer, `⚡ COLORE`, `No-Errori`, `Evidenziatore` personalizzabile (`Grigio/Ciano/Giallo/Anteprima`), `Pennello 1×1 / 3×3 / 5×5`, `◎ TROVA VOXEL` (camera 3D) ed `Evento` stagionale/anti-neve live istantaneo.
  - Nuovo selettore a tendina **`GIOCO`** in cima alla finestra che separa completamente i due pannelli **`MOD PIXELS (2D)`** e **`MOD VOXELS (3D)`** con auto-switch all'avvio del gioco.

---

## [26.5.5] - 2026-12-02 — [Scheda Completa](docs/releases/v26.5.5.md)

### Changed & Removed
- **Calibrazione 100% Automatica senza Auto-Hide (`ModMenuPresenter.cs`, `TargetedBotEngine.cs`, `MainForm.cs`)**: rimossi i pulsanti `CALIBRA` e `RESET` e l'auto-hide della finestra durante la calibrazione; la telemetria e il livello attivo si aggiornano continuamente in autonomia (`500 ms`) e allo start del bot.
- **Solo 2 Tasti Rapidi (`AppSettings.cs`, `IniConfigStore.cs`, `GlobalKeyboardHook.cs`, `MainForm.cs`)**: eliminati gli hotkey `F1` e `F2`; restano solo **`\`** (`Avvia / Ferma`) e **`N`** (`Mostra / Nascondi`), più **`ESC`** per lo stop di emergenza.

---

## [26.5.4] - 2026-12-02 — [Scheda Completa](docs/releases/v26.5.4.md)

### Added, Changed & Removed
- **Solo Motore In-Engine con Velocità Adattiva Veloce**: rimossi la vecchia modalità `Cursore`, i menu a tendina `Motore` e `Velocità` e tutto il codice legacy di movimento cursore (`SendInput`); la velocità si adatta automaticamente (`65 → 2200 px/frame`) alla dimensione del livello.
- **Selettore Eventi Stagionali & Anti-Neve (`Hook v4.4` in `AssemblyIlPatcher.cs`, `EventTriggerSystem::Start`, `UIWalkOn::Start`)**: nuova voce **`Evento`** nel Mod Menu per disattivare neve/particelle (`Nessuno`) o attivare qualsiasi tema stagionale del gioco (`Halloween`, `Natale`, `S. Valentino`, `S. Patrizio`, `Diwali`, `Pasqua`, `Founders`).

---

## [26.5.3] - 2026-12-02 — [Scheda Completa](docs/releases/v26.5.3.md)

### Added & Changed
- **Evidenziatore Personalizzabile Live (`Hook v4.3` in `AssemblyIlPatcher.cs`, `GameModService.cs`, `MainForm.cs`)**: scelta live del colore di evidenziazione tra `Grigio`, `Ciano`, `Giallo` e `Anteprima` (tinta pastello del colore reale della casella) con aggiornamento immediato su `UpdateGrayscale()` e `SetSingleCell()`.
- **Redesign Pixel-Art Stile *Coloring Pixels* (`ModTheme.cs`, `Presentation/Controls/*`, `MainForm.cs`)**: nuova palette Dark Craft + Oro Libro (`#201E26` / `#F4EFE6` / `#D8B266`), pulsanti 3D pixel-bevel molto più grandi e facili da cliccare, layout ampio `336px` con azioni principali in alto e switch `ON/OFF` pixel-art.
- **Nuova Icona `assets/PixelBot.ico`**: icona pixel-art multi-risoluzione ispirata a *Coloring Pixels* in versione moddata (cornice libro, griglia pixel, matita diagonale e scintilla mod ciano).

---

## [26.5.2] - 2026-12-01 — [Scheda Completa](docs/releases/v26.5.2.md)

### Added
- **Trova Pixel Mancante — Auto-Focus Camera (`Hook v4.2` in `AssemblyIlPatcher.cs`, `GameStateIpcBridge.cs`, `GameModService.cs`, `MainForm.cs`)**: nuovo pulsante **`◎ Trova`** che centra istantaneamente `Camera.main` sul prossimo pixel non colorato (ciclando tra tutti i mancanti a ogni click e regolando lo zoom se troppo lontano).

---

## [26.5.1] - 2026-12-01 — [Scheda Completa](docs/releases/v26.5.1.md)

### Added
- **Pennello Largo Live `1×1 / 3×3 / 5×5` (`Hook v4.1` in `AssemblyIlPatcher.cs`, `GameStateIpcBridge.cs`, `GameModService.cs`, `MainForm.cs`)**: iniettato `ClickTest::PB_ApplyBrush(int, int)` in `CastRay` con sincronizzazione live via `pb_brush.cfg` per colorare manualmente intere aree `3×3` o `5×5` con zero errori e pieno supporto GIF/salvataggio.

---

## [26.5.0] - 2026-12-01 — [Scheda Completa](docs/releases/v26.5.0.md)

### Added
- **Major #5 — Motore In-Engine a Mouse Libero (`Hook v4.0` in `AssemblyIlPatcher.cs`, `TargetedBotEngine.cs`, `GameModService.cs`, `MainForm.cs`)**:
  - Colorazione nativa direttamente dentro `ClickTest::Update()` (`PB_InEngineStep`) con **mouse libero** e supporto **background/Alt+Tab** (`Application.runInBackground = true`), preservando salvataggio, tavolozza, statistiche e animazione timelapse GIF.
  - Nuovo selettore **`Motore`** (`In-Engine` / `Cursore`), nuova velocità **`Istantaneo`** e pulsante rapido **`⚡ Colore`** per completare istantaneamente solo il numero selezionato.

---

## [26.4.6] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.6.md)

### Changed & Removed
- **Refactoring Completo Clean Layered Architecture + MVP**: riorganizzato l'intero codebase C# in 4 strati (`Core/`, `Application/`, `Infrastructure/`, `Presentation/`) con interfacce dedicate, `ModMenuPresenter`, `Program.cs` come Composition Root, `Modding/` spezzato in 4 classi coese (`SteamGameLocator`, `GameStateIpcBridge`, `AssemblyIlPatcher`, `GameModService`) e controlli UI separati in `Presentation/Controls/`.
- **Pulizia Codice Morto**: rimosso il vecchio `VisionEngine.cs` (23 KB non più utilizzato dalla `v26.4.0`) e ripulite le firme Win32 inutilizzate.

---

## [26.4.5] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.5.md)

### Changed
- **Restyling Completo Stile Mod Menu a 3 Colori (`src/ModMenuControls.cs`, `src/MainForm.cs`)**:
  - Nuova palette basilare a 3 colori medio-scuri (**Grafite `#262A33/#2F343F`**, **Argento `#ECEFF4/#9EA6B4`**, **Ciano Soft `#56B6C2`**) con leggera trasparenza (`Opacity = 0.94`) e ombra morbida (`CS_DROPSHADOW`).
  - Layout riorganizzato: tab bar a sottolineatura (`Mod Menu` | `Tasti`), barra telemetria unificata (`GRIGLIA | COLORI | PIXEL`), righe `MOD IN-GAME` con veri **Pill Toggle Switch**, card `BOT` compatta con `Velocità` inline e controlli arrotondati GDI+ personalizzati.

---

## [26.4.4] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.4.md)

### Fixed & Changed
- **Hotkey Contesto-Sicure e Consumo Tasto (`src/MainForm.cs`, `src/NativeMethods.cs`)**: le scorciatoie (`N`, `\`, `F1`, `F2`) si attivano solo con *Coloring Pixels* o *PixelBot* in primo piano, ignorano `Ctrl`/`Alt` e consumano il tasto (`return 1`) per non scrivere caratteri né attivare la rinomina di Windows (`F2`/`N`) sul Desktop o in altre applicazioni.
- **Nuovi Suoni Soft a Basso Volume (`src/SoftSound.cs`)**: rimossi tutti i `Console.Beep` e `SystemSounds` striduli e sostituiti con toni sinusoidali caldi sintetizzati in RAM a volume molto basso e con fade-in/fade-out morbido (`PlayClick`, `PlayReady`, `PlayComplete`, `PlayStop`).

---

## [26.4.3] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.3.md)

### Changed
- **Rimozione `CAMBIO COLORE` (Sempre Automatico)**: eliminata la tendina manuale `CAMBIO COLORE` (`src/MainForm.cs`, `src/BotEngine.cs`, `src/AppConfig.cs`); il bot utilizza sempre il cambio colore automatico e il selettore `VELOCITÀ` si estende ora a tutta larghezza.
- **Pulizia Minimalista Titoli ed Etichette UI**: rimossi tutti i commenti superflui tra parentesi e i testi ridondanti dai titoli e dai pulsanti (`MOD IN-GAME`, `AVVIA`, `SCORCIATOIE`, velocità pulite `0.50x`–`3.0x`, pulsanti essenziali `AutoCalibra`/`Reset`/`SALVA` e menu Tray compatto).

---

## [26.4.2] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.2.md)

### Fixed
- **Fix Riapertura PixelBot da Stato Nascosto (`src/MainForm.cs`, `src/Program.cs`, `src/NativeMethods.cs`)**:
  - Sostituito `RegisterHotKey` con **Hook Tastiera Globale `WH_KEYBOARD_LL`** così che **`N`**, **`\`** ed **`ESC`** funzionino sempre in modo affidabile anche quando la finestra è nascosta sopra *Coloring Pixels* in fullscreen (mantenendo `F1`/`F2` bloccati da nascosta).
  - Aggiunto **Wakeup Single-Instance (`EventWaitHandle`)**: cliccando sull'icona di PixelBot mentre è già in esecuzione nascosto, la finestra viene subito riportata in primo piano.
  - Aggiunta **Icona System Tray (`NotifyIcon`)** nell'area di notifica Windows con click per riaprire e menu contestuale rapido.
  - **Riapertura automatica (`ShowAppWindow`)** al completamento del disegno (100%) o allo stop di emergenza, con ripristino forzato `SW_RESTORE` + `TopMost` + `SetForegroundWindow`.

---

## [26.4.1] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.1.md)

### Fixed
- **Fix `InvalidProgramException` in `ClickTest::PB_ExportFullState` (`src/GameModPatcher.cs`)**: rimossa l'istruzione `ldloc.3` duplicata che impediva il caricamento del disegno in Unity (`???` sulla tavolozza) e aggiunta riparazione automatica in-place (`PB_HookV31`) con verifica completa dello stack IL su tutti i metodi patchati.

---

## [26.4.0] - 2026-12-01 — [Scheda Completa](docs/releases/v26.4.0.md) • [Guida Modding](docs/MODDING.md)

### Added
- **Major #4 — Mod Menu Live, Calibrazione Pixel-Perfect & Colorazione Mirata (Zero Onde)**:
  - **Motore Sniper Mirato (`src/BotEngine.cs`)**: colora **solo e soltanto le celle del colore attualmente selezionato** (zero onde sull'intero disegno!), raggruppando i pixel adiacenti dello stesso numero in micro-segmenti e cliccando esattamente al centro di ogni pixel quadrato isolato.
  - **Calibrazione Esatta Camera Unity (`src/GameModPatcher.cs` Hook v3 via `Mono.Cecil`)**: inverte matematicamente `ClickTest::CastRay` (`GridLayout.CellToWorld` + `Camera.main.WorldToScreenPoint`) per calcolare la dimensione esatta del pixel quadrato e le coordinate schermo di ogni cella su qualsiasi zoom, pan, DPI o forma irregolare.
  - **Telemetria 100% Automatica in GUI (`src/MainForm.cs`)**: rimossi i campi modificabili di `Griglia` e `N. Colori`, sostituiti da 3 badge live in sola lettura (`GRIGLIA`, `COLORI`, `PIXEL`).
  - **2 Mod In-Game Live (Senza dnSpy e Zero Chiusure del Gioco)**: pulsanti toggle **`● No-Errori: ON/OFF`** e **`● Evidenzia: ON/OFF`** con pre-installazione silenziosa dell'hook a gioco chiuso e controllo istantaneo in tempo reale.
  - Aggiunto [docs/MODDING.md](docs/MODDING.md) con la guida tecnica completa alle modifiche su `ClickTest`.

---

## [26.3.2] - 2026-12-01 — [Scheda Completa](docs/releases/v26.3.2.md)

### Changed
- **Redesign UI/UX Minimalista Dark HUD (`src/MainForm.cs`)**: nuova finestra borderless con angoli arrotondati nativi Windows 11 DWM (`DwmSetWindowAttribute`), header trascinabile con nuova icona pixel-art multi-risoluzione (`assets/PixelBot.ico`), palette scura Indigo (`#12141C` / `#6366F1`), layout compatto a 2 colonne e card stato calibrazione con LED dinamico.
- **Controlli `DarkDropdown` Owner-Drawn Custom**: sostituiti i `ComboBox` nativi di Windows Forms (che presentavano bordi e frecce bianche Win32) con selettori a tendina scuri disegnati in GDI+ e menu popup `DarkMenuRenderer`.
- **Nuove Scorciatoie (`F1`, `F2`, `\`, `N`) e Blocco Azioni da App Nascosta**: impostati `F1` (AutoCalibra CV), `F2` (Reset Calibrazione), `\` (Avvia/Ferma Bot) e `N` (Mostra/Nascondi App). Quando l'app viene nascosta, `F1` e `F2` vengono disattivati lasciando attivi esclusivamente `N` (per mostrare l'app) e `\` (per avviare/fermare la colorazione).

---

## [26.3.1] - 2026-12-01 — [Scheda Completa](docs/releases/v26.3.1.md)

### Changed
- **Movimento Hardware `SendInput` Assoluto (`NativeMethods.MoveCursorHardware`)**: ogni movimento del cursore invia pacchetti hardware `MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK` normalizzati (`0..65535`) oltre a `SetCursorPos`, garantendo la registrazione di ogni punto nella coda di input di Unity.
- **Doppia Scansione Diagonale Sub-Cella (`GetCellScreenSubPoint`)**: ogni cella `(r, c)` viene attraversata toccando due quadranti interni diagonali (`-0.18, -0.15` e `+0.18, +0.15`), evitando che il cursore scorra lungo la linea morta di `1px` tra due righe o colonne.
- **Recupero Closed-Loop a 2 Stadi con `yBias`**: esteso lo *Sniper Pass* a tutti i colori e aggiunto un secondo stadio di recupero con offset verticale traslato (`+0.18 × CellHeight`) nel caso lo Slot 1 della palette non risulti ancora completato.

---

## [26.3.0] - 2026-12-01 — [Scheda Completa](docs/releases/v26.3.0.md)

### Added
- **Major #3 — Migrazione completa dello stack a C# (.NET 10 Windows Forms + Win32 Native API)**: applicazione compilata in codice nativo x64 (`PixelBot.csproj`, `src/Program.cs`, `src/MainForm.cs`, `src/NativeMethods.cs`, `src/AppConfig.cs`).
- **Motore di Computer Vision Morfologico (`src/VisionEngine.cs`)**:
  - Cattura frame ultraveloce tramite `Bitmap.LockBits` (`~2 ms`).
  - **Connected-Component Labeling (Flood-Fill BFS)** + filtraggio densità locale per eliminare tutti i fiocchi di neve dell'evento invernale ed escludere l'HUD (`11%`, barra palette, pupazzo di neve).
  - **Estrazione Silhouette 2D Adattiva (`DrawableMask[r, c]`)**: campionamento `3×3` (9 punti interni per cella) per adattarsi a qualsiasi forma irregolare (es. sagoma di un cane con orecchie/zampe, personaggi, buchi interni, isole) generando segmenti orizzontali (`RowSegments[r]`) e verticali (`ColSegments[c]`).
- **Temporizzazione Hardware al Microsecondo, Segment-Edge Dwell e Verifica Closed-Loop (`src/BotEngine.cs`)**.
- **Cartella documentazione `docs/`**: aggiunti `docs/OVERVIEW.md`, `docs/ARCHITECTURE.md` e un documento `.md` dedicato per ogni release in `docs/releases/`.

---

## [26.2.2] - 2026-12-01 — [Scheda Completa](docs/releases/v26.2.2.md)

### Changed
- Cattura GDI in RAM (`BitBlt` + `GetDIBits`), rimozione calibrazione manuale in favore della sola AutoCalibrazione con filtro T anti-neve (`DRAW_THRESH = 75`), geometria centro-cella e Auto-Hide automatico della GUI sul gioco.

---

## [26.2.1] - 2026-05-20 *(ex v1.7.0)* — [Scheda Completa](docs/releases/v26.2.1.md)

### Added
- Smart skip celle non disegnabili, supporto fullscreen per AutoCalibra e compattazione UI a tab.

---

## [26.2.0] - 2026-05-19 *(ex v1.6.0)* — [Scheda Completa](docs/releases/v26.2.0.md)

### Added
- **Major #2 — Autocalibrazione automatica dei 4 bordi del canvas (`F5`)** e hotkey personalizzabile `HK_Auto`.

---

## [26.1.4] - 2026-05-19 *(ex v1.5.0)* — [Scheda Completa](docs/releases/v26.1.4.md)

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
- **Major #1 — Prima Release Stabile**: menu a tendina moltiplicatori di velocità (`0.50x` → `3.0x`) e protezione retrocompatibilità file `.ini`.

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
