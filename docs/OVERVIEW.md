# PixelBot — Cos'è, Cosa Fa e Guida Completa (`OVERVIEW.md`)

**PixelBot** è un'applicazione desktop nativa per Windows, sviluppata in **C# (.NET 10)** con un motore di **Computer Vision** integrato, progettata per completare automaticamente, rapidamente e con precisione al 100% qualsiasi livello del gioco [Coloring Pixels](https://store.steampowered.com/app/897330/Coloring_Pixels/) su Steam.

---

## 1. Cos'è PixelBot e Filosofia di Versionamento

Nato inizialmente come script di automazione in AutoHotkey v2 (`v0.1.0-alpha` → `v26.2.2`) ed evolutosi nella serie **`v26.3.X`** in un'applicazione compilata in **C# (.NET 10 Windows Forms + Win32 Native API + Computer Vision LockBits)**, PixelBot osserva in tempo reale la finestra di *Coloring Pixels*, riconosce la forma esatta del disegno sullo schermo e coordina i movimenti del mouse sincronizzandosi con il framerate del motore Unity del gioco.

Il progetto adotta lo schema di versionamento **`YY.MAJOR.PATCH`** (`ANNO.MODIFICA_GROSSA.MODIFICA_PICCOLA_O_BUGFIX`):
- **Secondo numero (`26.X.0`)**: incrementato **solo per modifiche architetturali o funzionalità grosse** (`26.1.0` = Prima release stabile con moltiplicatori velocità; `26.2.0` = Introduzione Autocalibrazione automatica; `26.3.0` = Migrazione completa stack a C# .NET con Computer Vision).
- **Terzo numero (`26.X.Y`)**: incrementato per **modifiche più piccole, miglioramenti di precisione, UI/UX o bugfix** (es. `26.3.1`, `26.3.2`).

---

## 2. Cosa Fa Principalmente

### 🔍 A. Vede lo Schermo e Riconosce Qualsiasi Forma (Computer Vision)
A differenza dei comuni macro-bot che si limitano a trascinare il mouse dentro un rettangolo fisso:
- **Riconosce disegni sagomati e irregolari**: che il livello sia un quadrato, la **sagoma di un cane** (con orecchie, coda e zampe separate da spazi vuoti), un alambicco, una ciambella con un buco al centro o un arcipelago di isole staccate, PixelBot ricostruisce la **mappa 2D esatta cella per cella (`DrawableMask[r, c]`)**.
- **Filtra automaticamente i disturbi dinamici (Anti-Neve & Anti-HUD)**: grazie all'analisi delle componenti connesse (Flood-Fill BFS) e al filtro di densità locale, ignora lo sfondo grigio antracite del gioco (`RGB 20, 20, 20`), scarta tutti i **fiocchi di neve** in caduta durante gli eventi stagionali (anche quando toccano il bordo del disegno) ed esclude il riquadro della percentuale (`11%`) e la barra della palette col pupazzo di neve.

### 🎯 B. Solo AutoCalibrazione, Auto-Hide e Blocco Azioni da Nascosta
- **Nessun click manuale sugli angoli**: basta premere **`F1`** (oppure direttamente **`Avvia / \`**) e il bot trova da solo i 4 estremi della sagoma al singolo pixel e calcola il centro matematico di ogni cella in base alle dimensioni `NxM` della griglia (`F2` per resettare).
- **Scompare da solo e blocca i tasti non necessari**: non appena avvii la calibrazione o nascondi la finestra con **`N`** (o col pulsante `—`), l'app **si nasconde automaticamente** e disattiva `F1`/`F2`. Da nascosta, le **uniche due azioni possibili** sono **togliere il nascosto (`N`)** e **avviare/fermare la colorazione (`\`)**.

### 🛡️ C. Precisione Chirurgica Sub-Cella e Verifica Closed-Loop
- **Iniezione Hardware `SendInput` Assoluta & Doppia Scansione Diagonale (`v26.3.1`)**: ogni cella viene attraversata toccando due quadranti interni diagonali (`-0.18, -0.15` e `+0.18, +0.15`) tramite pacchetti hardware `MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE`, evitando il bordo morto di `1px` della griglia.
- **Temporizzazione al Microsecondo (`QueryPerformanceCounter`) & Segment-Edge Dwell**: evita il bug dello `Sleep` standard di Windows (`15.6 ms`) e sosta per un frame intero sul primo e sull'ultimo pixel di ogni segmento della sagoma.
- **Verifica Visiva Closed-Loop della Palette**: a fine passata il bot ricontrolla visivamente il primo slot della palette colori in basso e la griglia: se qualche pixel è stato saltato da un drop di frame di Unity, esegue automaticamente il **recupero chirurgico (Sniper Pass + Passata Verticale Ortogonale + Shift Verticale `yBias`)** finché il colore non è completato al 100%.

---

## 3. Indice della Documentazione (`docs/`)

* [OVERVIEW.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/OVERVIEW.md) — Cos'è l'app, cosa fa e guida all'uso.
* [ARCHITECTURE.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/ARCHITECTURE.md) — Come funziona esattamente: architettura C#, pipeline Computer Vision e algoritmi.
* [MODDING.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/MODDING.md) — Guida tecnica alle Mod In-Game (`No-Errori`, `Evidenziatore`, `Auto-Detect Livello`) e riferimento dnSpy.
* **Storico completo delle Release (`docs/releases/`)**:
  * **Fase Prototipale (Alpha / Beta)**:
    * [v0.1.0-alpha.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.1.0-alpha.md) — Prototipo iniziale monoblocco (Alpha)
    * [v0.2.0-beta.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.2.0-beta.md) — Prima GUI, INI e calibrazione al click (Beta 1)
    * [v0.3.0-beta.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v0.3.0-beta.md) — Installer Inno Setup e icona (Beta 2)
  * **Serie `26.1.X` — Prima Release Stabile & Rifiniture Motore Base**:
    * [v26.1.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.0.md) — **Major #1**: Moltiplicatori velocità Dropdown e stabilità AHK v2
    * [v26.1.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.1.md) — Fix arrotondamento coordinate basse e ciclo bordi 4×4
    * [v26.1.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.2.md) — Architettura modulare in `src/`
    * [v26.1.3.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.3.md) — Fix bordi dinamici, Ciclo 3 Top/Bottom e lock protection
    * [v26.1.4.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.1.4.md) — Coordinate live in GUI e barra di avanzamento
  * **Serie `26.2.X` — Autocalibrazione Automatica & Ottimizzazione GDI**:
    * [v26.2.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.2.0.md) — **Major #2**: Introduzione Autocalibrazione automatica del canvas (`F5`)
    * [v26.2.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.2.1.md) — Smart skip celle nere, fix fullscreen e UI a tab
    * [v26.2.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.2.2.md) — Cattura GDI in RAM, geometria centro-cella, filtro anti-neve e solo AutoCalibrazione
  * **Serie `26.3.X` — Nuovo Stack C# (.NET 10) con Computer Vision Adattiva**:
    * [v26.3.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.3.0.md) — **Major #3**: Migrazione completa a C# (.NET) con Computer Vision per forme irregolari e recupero closed-loop
    * [v26.3.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.3.1.md) — Precisione chirurgica cursore sub-cella (doppia scansione diagonale) e hardware `SendInput`
    * [v26.3.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.3.2.md) — Redesign UI/UX Minimalista Dark HUD, `DarkDropdown` custom e tasti `F1/F2/\` e `N`
  * **Serie `26.4.X` — Mod Menu, Sniper Mirato & Patcher IL Integrato (Senza dnSpy)**:
    * [v26.4.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.0.md) — **Major #4**: Mod Menu con Patcher IL `Mono.Cecil`, 2 pulsanti live, telemetria automatica e Sniper Mirato (zero onde)
    * [v26.4.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.1.md) — Bugfix stack IL `PB_ExportFullState` (`PB_HookV31`) e riparazione automatica in-place
    * [v26.4.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.2.md) — Bugfix riapertura app da nascosta (`WH_KEYBOARD_LL`, Tray Icon, risveglio da icona e auto-show al 100%)
    * [v26.4.3.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.3.md) — Rimozione `CAMBIO COLORE` (sempre Auto) e pulizia minimalista titoli/etichette UI
    * [v26.4.4.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.4.md) — Hotkey contesto-sicure anti-interferenza e suoni soft a basso volume (`SoftSound.cs`)
    * [v26.4.5.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.5.md) — Restyling estetico Mod Menu a 3 colori medio-scuri, Pill Toggle Switch e trasparenza soft
    * [v26.4.6.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.4.6.md) — Refactoring Clean Layered Architecture + MVP e rimozione codice legacy (`VisionEngine.cs`)
  * **Serie `26.5.X` — Motore In-Engine (Mouse Libero) & Mod Gameplay Avanzate**:
    * [v26.5.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.0.md) — **Major #5**: Motore In-Engine dentro Unity (`Hook v4.0`), mouse libero in background, velocità `Istantaneo` e pulsante `⚡ Colore`
    * [v26.5.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.1.md) — Pennello Largo live (`1×1 / 3×3 / 5×5`) in `ClickTest::CastRay` (`Hook v4.1`)
    * [v26.5.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.2.md) — Trova Pixel Mancante (`◎ Trova` — Auto-Focus Camera Unity, `Hook v4.2`)
    * [v26.5.3.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.3.md) — Evidenziatore Personalizzabile live (`Hook v4.3`), restyling pixel-art *Coloring Pixels* e nuova icona moddata
    * [v26.5.4.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.4.md) — Solo Motore In-Engine a Velocità Adattiva Veloce (rimossi Cursore/Velocità) & Eventi Stagionali / Anti-Neve (`Hook v4.4`)
    * [v26.5.5.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.5.5.md) — Calibrazione 100% Automatica senza auto-hide e semplificazione a soli 2 tasti rapidi (`\` e `N` + `ESC`)
  * **Serie `26.6.X` — Multi-Gioco 2D (*Coloring Pixels*) + 3D (*Coloring Voxels*)**:
    * [v26.6.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.6.0.md) — **Major #6**: Supporto completo a *Coloring Voxels* (3D) con menu a tendina `GIOCO` in alto, 2 Mod Menu separati e `VoxelsIlPatcher` (`PB_VoxelHookV2`)
    * [v26.6.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.6.1.md) — UI/UX dinamica per gioco (Pietra Grafite + Smeraldo Voxel 3D), nuova icona app generica e icone dedicate nei singoli Mod Menu
    * [v26.6.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.6.2.md) — Picker visivi a 1 click (quadratini colore evidenziatore con `×` e colori rari, icone griglia pennello, icone eventi) e tooltip `(i)` custom
  * **Serie `26.7.X` — Supporto Completo a *WooLoop* (3° Mod Menu)**:
    * [v26.7.0.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.7.0.md) — **Major #7**: Supporto completo a *WooLoop* con `WooLoopIlPatcher` (`PB_WooLoopHookV4` con orbita realistica attorno ai pioli, frecce live e nodi 360°), velocità visiva scattante su tutti e 3 i giochi e 3° Mod Menu `MOD WOOLOOP`
    * [v26.7.1.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.7.1.md) — Stile UI/UX dedicato *WooLoop* (*Warm Wool Loom*, pioli, gomitolo, filo intrecciato, finestra compatta) & fix animazione livelli giganti (`PB_WooLoopHookV5`)
    * [v26.7.2.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.7.2.md) — Pulizia essenziale dei 3 Mod Menu, auto-detect con finestra portata davanti al gioco aperto e fix anti-downgrade sui patcher dopo aggiornamenti Steam
    * [v26.7.3.md](file:///C:/Workspace/Personal/ColoringPixelsBot/docs/releases/v26.7.3.md) — Evidenziatore **Adattivo** (`◈`) a base grigia in tempo reale su *Coloring Pixels* (`PB_HookV48`) e *Coloring Voxels* (`PB_VoxelHookV6`)
