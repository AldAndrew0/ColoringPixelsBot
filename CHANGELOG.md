# Changelog

Tutte le modifiche rilevanti a **PixelBot** sono documentate in questo file.
Il progetto utilizza lo schema di versionamento **`YY.MINOR.PATCH`** (`ANNO.VERSIONE.BUGFIX`) per le release stabili, preceduto dalle release **`Alpha`** e **`Beta`** per le prime bozze di sviluppo.

---

## [26.5.0] - 2026-05-20

### Added
- **Modulo GDI in memoria (`src/GDI.ahk`)**: cattura istantanea dell'area di gioco in un buffer RAM tramite Win32 GDI (`BitBlt` + `GetDIBits`) in `< 10 ms`.
- **Pre-scansione completa della matrice 2D (`_BuildDrawableGrid`)**: prima di avviare il loop dei colori, il bot analizza tutte le celle $(r, c)$ campionando 5 punti interni per cella (centro + 4 quadranti) e pre-calcola tutti i segmenti orizzontali contigui `RowSegments[r]`.
- **Cambio colore configurabile in GUI**: nuovo menu a tendina `Cambio Colore` nel tab *Bot* con supporto a `Auto (Gioco)`, `Rotellina Giù`, `Rotellina Su` e `Freccia Destra`.
- **Safety Guard finestra attiva & Stop di emergenza (`ESC`)**: il bot verifica continuamente che la finestra `ColoringPixels` sia in primo piano (fermandosi in sicurezza in caso di `Alt+Tab`) e introduce il tasto `ESC` per lo stop immediato.

### Changed
- **Zero chiamate `PixelGetColor` durante il disegno**: i Cicli 1, 2 e 3 leggono direttamente la matrice `GridMap` pre-calcolata in RAM, eliminando il collo di bottiglia DWM e il conflitto con le celle già colorate di nero durante la partita.
- **Geometria Centro-Cella (`SyncAutoCentersWithGrid`)**: `AutoCalibrate` salva i bordi esterni del canvas e calcola dinamicamente il centro matematico della prima e dell'ultima cella in base alle dimensioni `NxM` della griglia.
- **AutoCalibrazione con `WinGetClientPos` e Auto-Hide della GUI**: la finestra `+AlwaysOnTop` di PixelBot viene nascosta automaticamente durante la scansione per non interferire con il rilevamento del canvas; l'area di ricerca si adatta dinamicamente alla risoluzione e allo scaling DPI.

### Fixed
- Risolto bug nel Ciclo 1 che saltava intere righe su forme sottili o decentrate a causa del campionamento limitato a 5 punti fissi per riga.
- Risolto bug nel Ciclo 1 che invertiva `Direzione` anche sulle righe vuote saltate, causando trascinamenti diagonali indesiderati.
- Risolto bug nella calibrazione manuale che impostava `Calibrato := true` anche registrando solo `Angolo 2` senza `Angolo 1`, con normalizzazione automatica se gli angoli vengono cliccati in ordine inverso.
- Risolto blocco di 1 secondo sul thread di stop (`Sleep 1000` sostituito da timer asincrono `ShowTempTip`).
- Separata `InitHotkeys()` da `SaveAndApply()` per evitare beep, tooltip e riscrittura dell'INI a ogni avvio dell'app.
- Rimosso `PixelBot_Settings.ini` dal tracking Git.

---

## [26.4.0] - 2026-05-20 *(ex v1.7.0)*

### Added
- **Smart skip celle non disegnabili (`src/Bot.ahk`)**: il bot salta lo sfondo nero per supportare forme irregolari e buchi interni tramite campionamento luminosità e smart drag a segmenti.
- **Nuova UI compatta a 3 tab (`src/GUI.ahk`)**: interfaccia ridisegnata (`280×340px`) divisa nei tab `Bot`, `Calibra` e `Tasti`.

### Fixed
- **AutoCalibra fullscreen (`src/Calibration.ahk`)**: rilevamento dinamico della title bar tramite stile finestra `WS_CAPTION`.

---

## [26.3.0] - 2026-05-19 *(ex v1.6.0)*

### Added
- **Autocalibrazione automatica (`AutoCalibrate`, default `F5`)**: rileva in automatico i 4 bordi del canvas sullo sfondo nero tramite scansione coarse (`5px`) e raffinamento pixel-perfect (`1px`).
- Nuovo hotkey `HK_Auto` (`F5`) salvato su INI e personalizzabile dalla GUI.

---

## [26.2.0] - 2026-05-19 *(ex v1.5.0)*

### Added
- **Coordinate calibrate visibili in GUI**: visualizzazione in tempo reale di `X` e `Y` per entrambi gli angoli registrati.
- **Barra di avanzamento**: indicatore `Progress` e stato testuale del colore corrente (`🎨 Colore X / N`, `✅ Completato!`, `🛑 Fermato`).

---

## [26.1.3] - 2026-05-18 *(ex v1.4.0)*

### Fixed
- **BordiArray dinamico su griglie piccole**: `BorderColCount = Min(4, Colonne // 2)` evita sovrapposizioni o indici negativi su griglie con meno di 8 colonne.
- **Rifinitura bordi superiore e inferiore (Ciclo 3)**: aggiunta passata chirurgica sulle prime e ultime 4 righe (`TOP` e `BOTTOM`).
- **Protezione `IsWaiting` con `try/finally`**: impedisce il blocco permanente della calibrazione in caso di uscita anticipata o timeout.
- **Parsing input griglia con spazi**: normalizzazione stringhe come `32 x 32` o `32X32`.

---

## [26.1.2] - 2026-05-18 *(ex v1.3.2)*

### Changed
- Codice sorgente ristrutturato in moduli separati tramite `#Include` nella cartella `src/`.
- Centralizzate costanti `APP_VERSION` e `APP_TITLE` in `src/Config.ahk`.

### Fixed
- Corretta sintassi AHK v2 in `Hotkeys.ahk` e `ResetCal()`.
- Corretti percorsi icona e metadati in `installer/PixelBot_Setup.iss`.

---

## [26.1.1] - 2026-05-18 *(ex v1.3.1)*

### Fixed
- Corretto arrotondamento decimale sull'ultima riga (`Y_Max`) e ultima colonna (`X_Max`).
- Ottimizzato Ciclo 2 (rifinitura bordi verticali) eliminando i loop ridondanti.

---

## [26.1.0] - 2026-05-18 *(ex v1.3.0 — Prima Release Stabile)*

### Changed
- **Menu Velocità a Moltiplicatore (Dropdown)**: sostituito lo slider numerico con preset da `0.50x (Lento)` a `3.0x (Max)`.
- **Protezione retrocompatibilità INI**: conversione automatica dei vecchi valori interi di velocità salvati dalle versioni Beta.

---

## [0.3.0-beta] - 2026-05-18 *(ex v1.2.0 — Beta 2)*

### Added
- **Installer ufficiale Inno Setup**: installazione automatica in `AppData` senza richiesta di privilegi amministratore.
- **Icona personalizzata (`PixelBot.ico`)** e calibrazione al click con timeout di sicurezza (10s).

---

## [0.2.0-beta] - 2026-05-18 *(ex v1.1.0 — Beta 1)*

### Added
- Prima interfaccia grafica (GUI) con salvataggio impostazioni su `PixelBot_Settings.ini`.
- Hotkey dinamiche personalizzabili e primo algoritmo cross-hatching a doppio ciclo.

---

## [0.1.0-alpha] - 2026-05-18 *(ex v1.0.0 — Alpha)*

### Added
- Prototipo iniziale monoblocco di PixelBot in AutoHotkey v2.
