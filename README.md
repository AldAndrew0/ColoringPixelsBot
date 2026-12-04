# PixelBot 🎨🤖 (C# .NET Computer Vision Engine)

Un bot automatizzato nativo per Windows con motore di **Computer Vision** per completare automaticamente e senza mancare nessun pixel qualsiasi livello del gioco [Coloring Pixels](https://store.steampowered.com/app/897330/Coloring_Pixels/).

Riscritto integralmente in **C# (.NET 10 Windows Forms + Win32 Native API + Computer Vision `LockBits`)** a partire dalla serie **`v26.3.X`**, PixelBot osserva lo schermo in tempo reale, ricostruisce la sagoma esatta di qualsiasi disegno (quadrati, rettangoli, **forme irregolari come la sagoma di un cane**, personaggi, isole staccate o buchi interni), filtra i disturbi dinamici (come i fiocchi di neve) e verifica visivamente il completamento di ogni colore.

---

## ✨ Caratteristiche Principali

* 🧠 **Computer Vision Adattiva per Qualsiasi Forma (`VisionEngine.cs`)**:
  * **Filtro Componenti Connesse (BFS Flood-Fill) & Morfologia**: elimina automaticamente lo sfondo grigio antracite (`RGB 20,20,20`), tutti i **fiocchi di neve** in caduta (anche quelli a contatto col bordo del disegno) e l'HUD del gioco (`11%`, barra palette, pupazzo di neve).
  * **Mappa 2D per Forme Sagomate (Cane, Animali, Oggetti, Isole)**: campiona una matrice `3×3` (9 punti interni) per ogni cella `(r, c)` ed estrae sia i segmenti orizzontali contigui (`RowSegments[r]`) sia i segmenti verticali contigui (`ColSegments[c]`), alzando il mouse sugli spazi vuoti tra le parti della sagoma (es. tra le orecchie o tra le zampe di un cane).
* 🎯 **Solo AutoCalibrazione & Auto-Hide sul Gioco**:
  * Nessun click manuale sugli angoli: premi **`F5`** (o direttamente **`Avvia / Z`**) e il motore CV rileva da solo i bordi della sagoma e i centri matematici di ogni cella.
  * Appena premi **AutoCalibra** o **Avvia**, la finestra di PixelBot **si nasconde da sola** così da lasciare visibile esclusivamente *Coloring Pixels* (premi **`F4`** per riaprirla quando vuoi).
* 🛡️ **Precisione Chirurgica Sub-Cella & Verifica Closed-Loop (`v26.3.1`)**:
  * **Doppia Scansione Diagonale & Hardware `SendInput`**: ogni cella viene attraversata toccando 2 punti interni diagonali con pacchetti hardware `MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE`, evitando la linea morta di `1px` della griglia.
  * **Temporizzazione Hardware (`QueryPerformanceCounter`)**: scorrimento uniforme al microsecondo sincronizzato con il framerate di Unity + sosta chirurgica (`Segment-Edge Dwell`) sul primo e sull'ultimo pixel di ogni segmento della sagoma.
  * **Verifica Visiva Closed-Loop della Palette**: a fine passata controlla l'impronta visiva del primo slot della barra palette e le celle del canvas. Se Unity ha perso qualche pixel durante lo scorrimento orizzontale, esegue automaticamente il **recupero chirurgico (Sniper Pass + Passata Verticale Ortogonale + Shift Verticale `yBias`)** finché il colore non scala al successivo.

---

## 📚 Documentazione Completa (`docs/`)

Tutti i dettagli sul funzionamento interno e la storia di ogni versione sono disponibili nella cartella [`docs/`](docs/):

* 📖 **[Cos'è PixelBot e Cosa Fa (`docs/OVERVIEW.md`)](docs/OVERVIEW.md)**
* ⚙️ **[Come Funziona Esattamente — Architettura e Computer Vision (`docs/ARCHITECTURE.md`)](docs/ARCHITECTURE.md)**
* 🧩 **[Guida Modding In-Game — No-Errori, Evidenziatore e Auto-Detect (`docs/MODDING.md`)](docs/MODDING.md)**
* 🗂️ **Schede di tutte le Release (`docs/releases/`)**:
  * *Alpha / Beta*: [`v0.1.0-alpha`](docs/releases/v0.1.0-alpha.md) • [`v0.2.0-beta`](docs/releases/v0.2.0-beta.md) • [`v0.3.0-beta`](docs/releases/v0.3.0-beta.md)
  * *Serie 26.1 (Motore Base)*: [`v26.1.0`](docs/releases/v26.1.0.md) • [`v26.1.1`](docs/releases/v26.1.1.md) • [`v26.1.2`](docs/releases/v26.1.2.md) • [`v26.1.3`](docs/releases/v26.1.3.md) • [`v26.1.4`](docs/releases/v26.1.4.md)
  * *Serie 26.2 (AutoCalibrazione & GDI)*: [`v26.2.0`](docs/releases/v26.2.0.md) • [`v26.2.1`](docs/releases/v26.2.1.md) • [`v26.2.2`](docs/releases/v26.2.2.md)
  * *Serie 26.3 (C# .NET Computer Vision)*: [`v26.3.0`](docs/releases/v26.3.0.md) • [`v26.3.1`](docs/releases/v26.3.1.md) • [`v26.3.2`](docs/releases/v26.3.2.md)
  * *Serie 26.4 (Mod Menu & Clean Architecture)*: [`v26.4.0`](docs/releases/v26.4.0.md) • [`v26.4.1`](docs/releases/v26.4.1.md) • [`v26.4.2`](docs/releases/v26.4.2.md) • [`v26.4.3`](docs/releases/v26.4.3.md) • [`v26.4.4`](docs/releases/v26.4.4.md) • [`v26.4.5`](docs/releases/v26.4.5.md) • [`v26.4.6`](docs/releases/v26.4.6.md)
  * *Serie 26.5 (Motore In-Engine & Mod Avanzate)*: [`v26.5.0`](docs/releases/v26.5.0.md) • [`v26.5.1`](docs/releases/v26.5.1.md) • [`v26.5.2`](docs/releases/v26.5.2.md) • [`v26.5.3`](docs/releases/v26.5.3.md) • [`v26.5.4`](docs/releases/v26.5.4.md) • [`v26.5.5`](docs/releases/v26.5.5.md)
  * *Serie 26.6 (Multi-Gioco 2D Pixels + 3D Voxels)*: [`v26.6.0`](docs/releases/v26.6.0.md) • [`v26.6.1`](docs/releases/v26.6.1.md) • [`v26.6.2`](docs/releases/v26.6.2.md)
  * *Serie 26.7 (Multi-Gioco 3× con WooLoop)*: [`v26.7.0`](docs/releases/v26.7.0.md) • [`v26.7.1`](docs/releases/v26.7.1.md) • [`v26.7.2`](docs/releases/v26.7.2.md) • **[`v26.7.3 (Latest)`](docs/releases/v26.7.3.md)**

---

## 🚀 Download e Installazione

1. Vai nella sezione **[Releases](../../releases/latest)** su GitHub.
2. Scarica **`PixelBot_Installer_v26.7.3.exe`**.
3. Avvia l'installazione guidata (non richiede permessi di amministratore).

## ⌨️ Tasti Rapidi (Solo 2 Tasti Personalizzabili + Stop)

| Tasto | Funzione | Disponibilità |
|-------|----------|---------------|
| `\`   | **Avvia / Ferma** il bot (calibrazione e velocità 100% automatiche) | **Sempre attivo (anche da nascosta)** |
| `N`   | **Mostra / Nascondi** il pannello di PixelBot | **Sempre attivo (anche da nascosta)** |
| `ESC` | **Stop di emergenza** immediato | Sempre attivo durante il disegno |
