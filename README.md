# PixelBot 🎨🤖 (C# .NET Computer Vision Engine)

Un bot automatizzato nativo per Windows con motore di **Computer Vision** per completare automaticamente e senza mancare nessun pixel qualsiasi livello del gioco [Coloring Pixels](https://store.steampowered.com/app/897330/Coloring_Pixels/).

Riscritto integralmente in **C# (.NET Windows Forms + Win32 Native API + Computer Vision `LockBits`)** a partire dalla versione **`v26.6.0`**, PixelBot osserva lo schermo in tempo reale, ricostruisce la sagoma esatta di qualsiasi disegno (quadrati, rettangoli, **forme irregolari come la sagoma di un cane**, personaggi, isole staccate o buchi interni), filtra i disturbi dinamici (come i fiocchi di neve) e verifica visivamente il completamento di ogni colore.

---

## ✨ Caratteristiche Principali

* 🧠 **Computer Vision Adattiva per Qualsiasi Forma (`VisionEngine.cs`)**:
  * **Filtro Componenti Connesse (BFS Flood-Fill) & Morfologia**: elimina automaticamente lo sfondo grigio antracite (`RGB 20,20,20`), tutti i **fiocchi di neve** in caduta (anche quelli a contatto col bordo del disegno) e l'HUD del gioco (`11%`, barra palette, pupazzo di neve).
  * **Mappa 2D per Forme Sagomate (Cane, Animali, Oggetti, Isole)**: campiona una matrice `3×3` (9 punti interni) per ogni cella `(r, c)` ed estrae sia i segmenti orizzontali contigui (`RowSegments[r]`) sia i segmenti verticali contigui (`ColSegments[c]`), alzando il mouse sugli spazi vuoti tra le parti della sagoma (es. tra le orecchie o tra le zampe di un cane).
* 🎯 **Solo AutoCalibrazione & Auto-Hide sul Gioco**:
  * Nessun click manuale sugli angoli: premi **`F5`** (o direttamente **`Avvia / Z`**) e il motore CV rileva da solo i bordi della sagoma e i centri matematici di ogni cella.
  * Appena premi **AutoCalibra** o **Avvia**, la finestra di PixelBot **si nasconde da sola** così da lasciare visibile esclusivamente *Coloring Pixels* (premi **`F4`** per riaprirla quando vuoi).
* 🛡️ **Zero Pixel Mancati (Pacing al Microsecondo + Verifica Closed-Loop)**:
  * **Temporizzazione Hardware (`QueryPerformanceCounter`)**: scorrimento uniforme al microsecondo sincronizzato con il framerate di Unity + sosta chirurgica (`Segment-Edge Dwell`) sul primo e sull'ultimo pixel di ogni segmento della sagoma.
  * **Verifica Visiva Closed-Loop della Palette**: a fine passata controlla l'impronta visiva del primo slot della barra palette e le celle del canvas. Se Unity ha perso qualche pixel durante lo scorrimento orizzontale, esegue automaticamente il **recupero chirurgico (Sniper Pass + Passata Verticale Ortogonale sui `ColSegments`)** finché il colore non scala al successivo.

---

## 📚 Documentazione Completa (`docs/`)

Tutti i dettagli sul funzionamento interno e la storia di ogni versione sono disponibili nella cartella [`docs/`](docs/):

* 📖 **[Cos'è PixelBot e Cosa Fa (`docs/OVERVIEW.md`)](docs/OVERVIEW.md)**
* ⚙️ **[Come Funziona Esattamente — Architettura e Computer Vision (`docs/ARCHITECTURE.md`)](docs/ARCHITECTURE.md)**
* 🗂️ **Schede di tutte le Release (`docs/releases/`)**:
  * [`v0.1.0-alpha`](docs/releases/v0.1.0-alpha.md) • [`v0.2.0-beta`](docs/releases/v0.2.0-beta.md) • [`v0.3.0-beta`](docs/releases/v0.3.0-beta.md)
  * [`v26.1.0`](docs/releases/v26.1.0.md) • [`v26.1.1`](docs/releases/v26.1.1.md) • [`v26.1.2`](docs/releases/v26.1.2.md) • [`v26.1.3`](docs/releases/v26.1.3.md)
  * [`v26.2.0`](docs/releases/v26.2.0.md) • [`v26.3.0`](docs/releases/v26.3.0.md) • [`v26.4.0`](docs/releases/v26.4.0.md) • [`v26.5.0`](docs/releases/v26.5.0.md) • **[`v26.6.0 (Latest)`](docs/releases/v26.6.0.md)**

---

## 🚀 Download e Installazione

1. Vai nella sezione **[Releases](../../releases/latest)** su GitHub.
2. Scarica **`PixelBot_Installer_v26.6.0.exe`**.
3. Avvia l'installazione guidata (non richiede permessi di amministratore).

## ⌨️ Tasti Rapidi

| Tasto | Funzione |
|-------|----------|
| `F5`  | **AutoCalibra CV**: rileva automaticamente la sagoma e nasconde la GUI |
| `Z`   | **Avvia / Ferma** il bot (esegue anche AutoCalibra CV e nasconde la GUI) |
| `F3`  | Resetta la calibrazione corrente |
| `F4`  | Mostra / Nascondi il pannello di PixelBot |
| `ESC` | **Stop di emergenza** immediato |

## 🛠️ Compilazione per Sviluppatori (.NET 10)

```powershell
dotnet publish PixelBot.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\PixelBot_Setup.iss
```
