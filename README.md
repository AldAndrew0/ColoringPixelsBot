# PixelBot 🎨🤖

Un bot automatizzato, ultra-veloce e preciso per completare automaticamente i livelli del gioco [Coloring Pixels](https://store.steampowered.com/app/897330/Coloring_Pixels/).

Scritto in **AutoHotkey v2.0** con cattura schermo in memoria tramite **Win32 GDI (`BitBlt` + `GetDIBits`)**, PixelBot è dotato di un'interfaccia grafica compatta a 3 tab, autocalibrazione GDI con geometria centro-cella e un algoritmo cross-hatching a segmenti pre-calcolati in RAM.

## ✨ Caratteristiche Principali

* 🎛️ **Interfaccia Compatta a 3 Tab (`Bot` | `Calibra` | `Tasti`)**: Gestisci griglia, colori, velocità, modalità di cambio colore, calibrazione e scorciatoie da un'unica finestra sempre in primo piano.
* ⚡ **Motore GDI in RAM (`v26.5.0`)**: Cattura l'intero canvas in memoria in `< 10 ms` prima di iniziare a colorare, pre-calcolando la matrice booleana 2D di tutte le celle disegnabili e i segmenti orizzontali contigui. **Zero chiamate `PixelGetColor` durante il disegno** e nessuna interferenza con le celle già colorate di nero.
* 🎯 **AutoCalibrazione GDI & Geometria Centro-Cella (`F5`)**: Nasconde automaticamente la GUI del bot durante la scansione, legge l'area client reale della finestra (`WinGetClientPos`, compatibile con qualsiasi scaling DPI, finestra o fullscreen) e calcola il centro matematico della prima e dell'ultima cella in base alle dimensioni `NxM`.
* 🔄 **Cambio Colore Configurabile**: Supporta sia l'auto-switch nativo del gioco (`Auto (Gioco)`), sia il cambio colore attivo a fine passata (`Rotellina Giù`, `Rotellina Su`, `Freccia Destra`).
* 🛡️ **Sicurezza Operativa & Stop Istantaneo**: Interrompe immediatamente il mouse se la finestra di *Coloring Pixels* perde il focus (`Alt+Tab`) e supporta lo stop di emergenza istantaneo tramite `ESC` o il tasto di avvio.
* 💾 **Persistenza Automatica su INI**: Tutte le impostazioni e le hotkey personalizzate vengono salvate automaticamente in `PixelBot_Settings.ini`.

## 🚀 Download e Installazione

1. Vai nella sezione **[Releases](../../releases/latest)** qui a destra su GitHub.
2. Scarica il file **`PixelBot_Installer_v26.5.0.exe`**.
3. Avvia l'installazione guidata (non richiede permessi di amministratore).
4. Avvia **PixelBot**!

## ⚙️ Come si usa

1. Apri un livello su *Coloring Pixels* e assicurati che il disegno sia ben visibile sullo schermo.
2. Nel tab **Bot**, inserisci le **Dimensioni della Griglia** (es. `32x32`, `100x100`), il **N. Colori**, la **Velocità** e la modalità di **Cambio Colore**.
3. **Calibrazione** (Tab **Calibra**):
   * **Automatica (Consigliata)**: Premi `F5` (o clicca su **🤖 AutoCalibra**). Il bot nasconderà per un istante il pannello, rileverà i bordi del disegno e calcolerà i centri cella.
   * **Manuale**: Premi `F1` e fai *Click Sinistro* sul centro della cella in alto a sinistra; premi `F2` e fai *Click Sinistro* sul centro della cella in basso a destra.
4. Premi **`Z`** (o il tuo tasto personalizzato) per avviare la colorazione! Puoi fermare il bot in qualsiasi istante premendo **`Z`** oppure **`ESC`**.

## ⌨️ Tasti Rapidi (Personalizzabili)

| Tasto | Funzione |
|-------|----------|
| `F5`  | **AutoCalibra** automaticamente il canvas via GDI |
| `F1`  | Registra manualmente l'angolo in alto a sinistra |
| `F2`  | Registra manualmente l'angolo in basso a destra |
| `F3`  | Resetta la calibrazione degli angoli |
| `Z`   | **Avvia / Ferma** il bot |
| `ESC` | **Stop di emergenza** immediato durante la colorazione |
| `F4`  | Mostra / Nascondi la finestra del pannello |

## 🏷️ Schema di Versionamento

A partire dal refactoring stabile, il progetto adotta lo schema **`YY.MINOR.PATCH`** (es. `26.1.0` → `26.5.0`), preceduto dalle fasi prototipali `Alpha` e `Beta`:

* **`v0.1.0-alpha` – `v0.3.0-beta`**: Prime bozze prototipali, introduzione della prima GUI e del primo script installer.
* **`v26.X.0`**: Nuove funzionalità importanti o refactoring architetturali nell'anno corrente (`2026`).
* **`v26.X.Y`**: Correzioni di bug e ottimizzazioni minori della versione `26.X`.

## 🛠️ Per gli Sviluppatori

* Il bot è scritto in **AutoHotkey v2.0**, suddiviso in moduli nella cartella `src/`.
* Compila l'eseguibile con **Ahk2Exe** puntando a `PixelBot.ahk` (entry point nella root).
* Crea il setup di installazione con **Inno Setup 6** usando `installer/PixelBot_Setup.iss`.

### Struttura del progetto

```
ColoringPixelsBot/
├── PixelBot.ahk          ← entry point (bootstrap, direttive e #Include)
├── README.md
├── CHANGELOG.md
├── .gitignore
├── src/
│   ├── Config.ahk        ← versione, stato globale, lettura INI
│   ├── GDI.ahk           ← cattura schermo in RAM (BitBlt / GetDIBits)
│   ├── Calibration.ahk   ← calibrazione manuale/auto e geometria centro-cella
│   ├── Bot.ahk           ← motore cross-hatching a segmenti GDI + safety guard
│   ├── GUI.ahk           ← interfaccia grafica compatta a 3 tab
│   └── Hotkeys.ahk       ← gestione hotkey dinamiche e salvataggio INI
├── assets/
│   └── PixelBot.ico
└── installer/
    └── PixelBot_Setup.iss
```
