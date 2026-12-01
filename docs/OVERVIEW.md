# PixelBot — Cos'è, Cosa Fa e Guida Completa (`OVERVIEW.md`)

**PixelBot** è un'applicazione desktop nativa per Windows, sviluppata in **C# (.NET)** con un motore di **Computer Vision** integrato, progettata per completare automaticamente, rapidamente e con precisione al 100% qualsiasi livello del gioco [Coloring Pixels](https://store.steampowered.com/app/897330/Coloring_Pixels/) su Steam.

---

## 1. Cos'è PixelBot

Nato inizialmente come script di automazione in AutoHotkey v2 (`v0.1.0-alpha` → `v26.5.0`) ed evolutosi nella versione **`v26.6.0`** in un'applicazione compilata in **C# (.NET Windows Forms + Win32 Native API + Computer Vision LockBits)**, PixelBot osserva in tempo reale la finestra di *Coloring Pixels*, riconosce la forma esatta del disegno sullo schermo e coordina i movimenti del mouse sincronizzandosi con il framerate del motore Unity del gioco.

---

## 2. Cosa Fa Principamente

### 🔍 A. Vede lo Schermo e Riconosce Qualsiasi Forma (Computer Vision)
A differenza dei comuni macro-bot che si limitano a trascinare il mouse dentro un rettangolo fisso:
- **Riconosce disegni sagomati e irregolari**: che il livello sia un quadrato, la **sagoma di un cane** (con orecchie, coda e zampe separate da spazi vuoti), un alambicco, una ciambella con un buco al centro o un arcipelago di isole staccate, PixelBot ricostruisce la **mappa 2D esatta cella per cella (`DrawableMask[r, c]`)**.
- **Filtra automaticamente i disturbi dinamici (Anti-Neve & Anti-HUD)**: grazie all'analisi delle componenti connesse (Flood-Fill BFS) e all'apertura morfologica, ignora lo sfondo grigio antracite del gioco (`RGB 20, 20, 20`), scarta tutti i **fiocchi di neve** in caduta durante gli eventi stagionali (anche quando toccano il bordo del disegno) ed esclude il riquadro della percentuale (`11%`) e la barra della palette col pupazzo di neve.

### 🎯 B. Solo AutoCalibrazione e Auto-Hide sul Gioco
- **Nessun click manuale sugli angoli**: non serve più registrare a mano `Angolo 1` e `Angolo 2`. Basta premere **`F5`** (oppure direttamente **`Avvia / Z`**): il bot trova da solo i 4 estremi della sagoma al singolo pixel e calcola il centro matematico di ogni cella in base alle dimensioni `NxM` della griglia.
- **Scompare da solo per mostrare solo il gioco**: non appena avvii la calibrazione o la colorazione, la finestra di PixelBot **si nasconde automaticamente** così che sullo schermo resti visibile esclusivamente *Coloring Pixels*. Puoi richiamare o nascondere il pannello in qualsiasi momento premendo **`F4`**.

### 🛡️ C. Non Manca Nemmeno un Pixel (Pacing Hardware + Verifica Closed-Loop)
- **Temporizzazione al Microsecondo (`QueryPerformanceCounter`)**: evita il bug dello `Sleep` standard di Windows (`15.6 ms`) che faceva saltare più celle all'interno dello stesso frame di Unity.
- **Sosta Chirurgica sui Bordi Sagomati (Segment-Edge Dwell)**: quando il disegno ha una forma irregolare (es. le orecchie o le zampe di un cane), ogni riga è composta da più segmenti staccati. Il bot solleva il mouse sugli spazi vuoti e sosta per un frame intero sul primo e sull'ultimo pixel di ogni segmento prima di muoversi o rilasciare il click.
- **Verifica Visiva Closed-Loop della Palette**: a fine passata il bot ricontrolla visivamente il primo slot della palette colori in basso e la griglia:
  - Se vede che alcune celle sono rimaste bianche/intatte o che lo slot del colore corrente nella palette non è ancora scalato al colore successivo, esegue automaticamente un **recupero chirurgico (Sniper Pass + Passata Verticale Ortogonale)** finché il colore non è effettivamente completato al 100%.

---

## 3. Interfaccia e Controlli

L'interfaccia si apre nell'angolo in alto a destra dello schermo ed è divisa in **2 schede**:

1. **Tab `🤖 Bot & Calibra`**:
   - **Griglia (`NxM`)**: dimensioni del livello indicate da *Coloring Pixels* (es. `32x32`, `100x100`, `150x90`).
   - **N. Colori**: numero totale di colori del livello.
   - **Velocità**: da `0.50x (Lento)` a `3.0x (Max)` per regolare i microsecondi di passo tra una cella e l'altra.
   - **Cambio Colore**: `Auto (Gioco)` (default, con verifica automatica dello scorrimento della palette), `Rotellina Giù`, `Rotellina Su`, `Freccia Destra`.
   - **Pulsanti**: `🤖 AutoCalibra (F5)`, `🔄 Reset` e `▶ AVVIA (Nasconde GUI e Colora)`.
2. **Tab `⌨ Tasti`**:
   - Personalizzazione rapida dei tasti globali per `AutoCalibra` (`F5`), `Reset` (`F3`) e `Avvia/Stop` (`Z`), salvati automaticamente in `PixelBot_Settings.ini`.
   - Tasti fissi di sistema: **`F4`** (Mostra/Nascondi finestra) ed **`ESC`** (Stop di emergenza istantaneo).

---

## 4. Indice della Documentazione (`docs/`)

* [OVERVIEW.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/OVERVIEW.md) — Cos'è l'app, cosa fa e guida all'uso.
* [ARCHITECTURE.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/ARCHITECTURE.md) — Come funziona esattamente: architettura C#, pipeline Computer Vision e algoritmi.
* **Storico completo delle Release (`docs/releases/`)**:
  * [v0.1.0-alpha.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.1.0-alpha.md) — Prototipo iniziale monoblocco (Alpha)
  * [v0.2.0-beta.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.2.0-beta.md) — Prima GUI, INI e calibrazione al click (Beta 1)
  * [v0.3.0-beta.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.3.0-beta.md) — Installer Inno Setup e icona (Beta 2)
  * [v26.1.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.0.md) — Prima Release Stabile: moltiplicatori velocità Dropdown
  * [v26.1.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.1.md) — Fix arrotondamento coordinate basse e ciclo bordi 4×4
  * [v26.1.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.2.md) — Architettura modulare in `src/`
  * [v26.1.3.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.3.md) — Fix bordi dinamici, Ciclo 3 Top/Bottom e lock protection
  * [v26.2.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.2.0.md) — Coordinate live in GUI e barra di avanzamento
  * [v26.3.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.3.0.md) — Autocalibrazione automatica del canvas (`F5`)
  * [v26.4.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.0.md) — Smart skip celle nere e UI a 3 tab
  * [v26.5.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.0.md) — Motore GDI in RAM, geometria centro-cella e solo AutoCalibrazione
  * [v26.6.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.6.0.md) — Migrazione a C# (.NET) con Computer Vision adattiva e recupero pixel
