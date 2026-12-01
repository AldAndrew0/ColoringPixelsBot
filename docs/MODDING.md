# 🎨 Guida Modding Coloring Pixels — Dal Modding Manuale con dnSpy al Mod Menu Integrato (`MODDING.md`)

Questo documento documenta le modifiche al codice sorgente di **Coloring Pixels** (`Assembly-CSharp.dll`) sia nella loro versione **automatica integrata in PixelBot (`v26.4.0` via `Mono.Cecil`, senza dnSpy)** sia nella **guida tecnica di riferimento con dnSpy** da cui deriva l'implementazione.

---

## 📌 Scopo delle Modifiche

Le modifiche applicate alla classe `ClickTest` in `ColoringPixels_Data\Managed\Assembly-CSharp.dll` introducono tre funzionalità non presenti ufficialmente nel gioco:

1. **Auto-Cancellazione Errori (`No-Errori`)**: Rifiuta istantaneamente i click errati. Il gioco non registra l'errore e il pixel rimane vuoto (stato `-1`).
2. **Evidenziatore Dinamico (`Evidenzia`)**: Colora temporaneamente di grigio (`Color.grey`) tutte le caselle vuote che corrispondono al numero attualmente selezionato nella tavolozza.
3. **Auto-Rilevamento Live del Livello (`PB_ExportLevelInfo`)**: Esporta in automatico `xMax`, `yMax`, numero di colori totali e colori rimanenti del disegno aperto così che **PixelBot** imposti da solo griglia e numero di colori prima ancora di iniziare l'autocalibrazione.

---

## ⚡ Come funziona in PixelBot `v26.4.0` (Automatico, Senza dnSpy e Senza Chiudere il Gioco)

A partire dalla release **`v26.4.0`**, non è più necessario scaricare o aprire **dnSpy**: PixelBot incorpora direttamente il motore **Mono.Cecil** (`src/GameModPatcher.cs`), ovvero la stessa libreria di manipolazione bytecode IL usata internamente da dnSpy.

### 1. Pre-installazione Silenziosa e Backup Automatico
- All'avvio di PixelBot (quando *Coloring Pixels* non è aperto), `GameModPatcher.EnsureHookPreinstalledSilently()` individua automaticamente `ColoringPixels_Data\Managed\Assembly-CSharp.dll` e crea una copia di sicurezza pulita (`Assembly-CSharp_PixelBot_Clean.dll` / `Assembly-CSharp_BACKUP.dll`).
- Inietta nella classe `ClickTest` l'hook leggero (`PB_NoErrors`, `PB_Highlighter`, `PB_Tick`, `PB_LastInfoHash`, `PB_SyncFlags`, `PB_ExportLevelInfo`) collegato a `Setup()`, `Update()`, `UpdateGrayscale()` e `SetSingleCell(int x, int y)`.

### 2. Toggle Live in Tempo Reale (Zero Chiusura del Gioco)
- Una volta presente l'hook, i due pulsanti **`● No-Errori: ON / OFF`** e **`● Evidenzia: ON / OFF`** nel Mod Menu scrivono o rimuovono istantaneamente i file flag `pb_noerrors.flag` e `pb_highlight.flag`.
- Il gioco legge i flag ogni 15 frame (`~0.25 s`) tramite `PB_SyncFlags()` e aggiorna l'evidenziazione in tempo reale chiamando `UpdateGrayscale()`, **senza mai chiudere né riavviare Coloring Pixels**.

### 3. Calibrazione Pixel-Perfect dalla Camera Unity & Colorazione Mirata (Zero Onde)
- L'hook v3 in `ClickTest` (`PB_ExportFullState`) inverte esattamente la formula di `ClickTest::CastRay` (`GridLayout.CellToWorld` + `Camera.main.WorldToScreenPoint`) ed esporta `pb_state.txt` con:
  - Dimensioni della griglia (`xMax × yMax`), colori totali/rimanenti e `selectedColourID`.
  - Coordinate schermo esatte al centesimo di pixel dei centri delle celle `(0, 0)` e `(xMax - 1, yMax - 1)` → permette a PixelBot di conoscere la grandezza esatta del singolo pixel quadrato su qualsiasi zoom, pan o forma irregolare.
  - Elenco esatto `(i:j)` delle sole celle vuote corrispondenti al colore selezionato (le stesse evidenziate dall'Evidenziatore): il bot colpisce **solo e soltanto quei pixel quadrati** senza mai fare onde a vuoto su tutta la griglia.

---

## 💻 Codice Sorgente di Riferimento delle Modifiche (Guida Originale dnSpy)

Di seguito è conservata la procedura tecnica manuale completa su `ClickTest` in `Assembly-CSharp.dll`, utilizzata come specifica per l'iniezione bytecode IL di `GameModPatcher.cs`.

### Fase 1: Strumenti e Preparazione (Riferimento Manuale)

1. **Percorso del file di gioco**:
   - Steam → Libreria → tasto destro su **Coloring Pixels** → *Gestisci* → *Sfoglia i file locali*.
   - Apri `ColoringPixels_Data\Managed\Assembly-CSharp.dll`.
   - Crea sempre una copia di sicurezza `Assembly-CSharp_BACKUP.dll`.
2. **Strumento manuale (solo se si vuole ispezionare l'IL manualmente)**:
   - [dnSpy su GitHub](https://github.com/dnSpy/dnSpy/releases) (`dnSpy-net-win64.zip`).
   - Espandi `Assembly-CSharp` → `Assembly-CSharp.dll` → `-` (spazio dei nomi globale) → classe **`ClickTest`**.

### Fase 2: Modifica di `ClickTest.UpdateGrayscale()` (Evidenziatore Dinamico)

Questa modifica garantisce che l'evidenziatore colori di grigio tutte le caselle vuote (`savedGridValues[i, j] == -1`) corrispondenti al `selectedColourID` corrente su tutta la mappa:

```csharp
using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class ClickTest : MonoBehaviour
{
    public void UpdateGrayscale()
    {
        for (int i = 0; i < this.xMax; i++)
        {
            for (int j = 0; j < this.yMax; j++)
            {
                if (this.savedGridValues[i, j] == -1)
                {
                    Color color;
                    if (this.selectedColourID == this.mainGridValues[i, j])
                    {
                        color = Color.grey;
                    }
                    else
                    {
                        color = Color.white;
                    }
                    Vector3Int position = new Vector3Int(i, j, 0);
                    this.tilemap.SetTileFlags(position, TileFlags.None);
                    this.tilemap.SetColor(position, color);
                }
                if (this.savedGridValues[i, j] > 0 && this.crossLevel.grayscale)
                {
                    Color color2 = this.crossLevel.colours[this.savedGridValues[i, j] - 1];
                    if (this.selectedColourID != this.savedGridValues[i, j])
                    {
                        color2 = color2.CheckGrayScale(this.crossLevel);
                    }
                    color2.r = this.Clamp(color2.r, 0.2f, 1f);
                    color2.g = this.Clamp(color2.g, 0.2f, 1f);
                    color2.b = this.Clamp(color2.b, 0.2f, 1f);
                    if (this.crossLevel.highContrast >= 2 && this.savedGridValues[i, j] != this.mainGridValues[i, j])
                    {
                        color2 = Color.white;
                    }
                    Vector3Int position2 = new Vector3Int(i, j, 0);
                    this.tilemap.SetTileFlags(position2, TileFlags.None);
                    this.tilemap.SetColor(position2, color2);
                }
            }
        }
    }
}
```

> **In PixelBot `v26.4.0`**: il ramo `if (this.selectedColourID == this.mainGridValues[i, j])` è condizionato al flag live `ClickTest.PB_Highlighter`, così da poter accendere e spegnere l'evidenziatore istantaneamente dal Mod Menu.

### Fase 3: Modifica di `ClickTest.SetSingleCell(int x, int y)` (Auto-Cancellazione Errori + Evidenziatore)

Questa modifica intercetta i click in tempo reale per rifiutare gli errori (`savedGridValues[x, y] = -1`) e mantenere l'evidenziazione dinamica sul singolo pixel:

```csharp
using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class ClickTest : MonoBehaviour
{
    public void SetSingleCell(int x, int y)
    {
        if (this.crossLevel == null)
        {
            this.crossLevel = CrossLevelStorageHolder.inst;
        }
        if (this.crossLevel != null)
        {
            Vector3Int position = new Vector3Int(x, y, 0);
            if (this.mainGridValues[x, y] != 0)
            {
                // BLOCCA CLICK ERRATI
                if (this.savedGridValues[x, y] != -1 && this.savedGridValues[x, y] != this.mainGridValues[x, y])
                {
                    this.savedGridValues[x, y] = -1;
                }

                if (this.savedGridValues[x, y] == -1 || ((this.crossLevel.highContrast == 2 || this.crossLevel.highContrast == 3) && this.mainGridValues[x, y] != this.savedGridValues[x, y]))
                {
                    // EVIDENZIATORE DINAMICO
                    Color cellColor = new Color(1f, 1f, 1f);
                    if (this.savedGridValues[x, y] == -1 && this.selectedColourID == this.mainGridValues[x, y])
                    {
                        cellColor = Color.grey;
                    }
                    this.tileNorm[this.mainGridValues[x, y] - 1].color = cellColor;
                    this.tilemap.SetTile(position, this.tileNorm[this.mainGridValues[x, y] - 1]);
                    this.tilemap.RefreshTile(position);
                    return;
                }
                if (this.mainGridValues[x, y] != this.savedGridValues[x, y])
                {
                    Color color = this.crossLevel.colours[this.savedGridValues[x, y] - 1];
                    if (this.selectedColourID != this.savedGridValues[x, y])
                    {
                        color = color.CheckGrayScale(this.crossLevel);
                    }
                    color.r = this.Clamp(color.r, 0.2f, 1f);
                    color.g = this.Clamp(color.g, 0.2f, 1f);
                    color.b = this.Clamp(color.b, 0.2f, 1f);
                    this.tileNorm[this.mainGridValues[x, y] - 1].color = color;
                    this.tilemap.SetTile(position, this.tileNorm[this.mainGridValues[x, y] - 1]);
                    this.tilemap.RefreshTile(position);
                    return;
                }
                Color color2 = this.crossLevel.colours[this.mainGridValues[x, y] - 1];
                if (this.selectedColourID != this.savedGridValues[x, y])
                {
                    color2 = color2.CheckGrayScale(this.crossLevel);
                }
                this.tileDone.color = color2;
                this.tilemap.SetTile(position, this.tileDone);
            }
        }
    }
}
```

> **In PixelBot `v26.4.0`**: il blocco `// BLOCCA CLICK ERRATI` è condizionato al flag live `ClickTest.PB_NoErrors` e il blocco `// EVIDENZIATORE DINAMICO` al flag live `ClickTest.PB_Highlighter`.

---

## ⚠️ Nota sugli Aggiornamenti Ufficiali di Steam

Se gli sviluppatori rilasciano una patch ufficiale di *Coloring Pixels* su Steam, il file `Assembly-CSharp.dll` viene sovrascritto da Steam. Con **PixelBot `v26.4.0`** non devi ripetere nessuna procedura manuale: appena apri PixelBot a gioco chiuso (oppure appena chiudi il gioco), `GameModPatcher` rileva automaticamente la nuova DLL e re-installa l'hook in una frazione di secondo mantenendo intatte tutte le tue preferenze.
