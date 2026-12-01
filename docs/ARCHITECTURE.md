# Architettura Tecnica e Funzionamento Interno (`ARCHITECTURE.md`)

Questo documento descrive nel dettaglio come funziona internamente **PixelBot (`Serie v26.3.X`)**, spiegando la pipeline di **Computer Vision**, la matematica della **geometria sub-pixel per forme irregolari**, il sistema di **temporizzazione hardware al microsecondo con scansione diagonale sub-cella** e il ciclo di **verifica closed-loop**.

---

## 1. Diagramma del Flusso Operativo

```mermaid
flowchart TD
    A["Avvio Bot (Tasto Z o Pulsante Avvia)"] --> B["Auto-Hide Finestra GUI (MainGui.Hide)"]
    B --> C["Cattura Area Client di ColoringPixels in RAM (LockBits ~2ms)"]
    C --> D["Pipeline Computer Vision: Rimozione Sfondo RGB(20,20,20) + Filtro Blob Anti-Neve"]
    D --> E["Apertura Morfologica & Estrazione Bounding Box [EdgeLeft..EdgeRight, EdgeTop..EdgeBottom]"]
    E --> F["Campionamento 3x3 per Cella (Cols x Rows) -> Matrice 2D DrawableMask[r, c]"]
    F --> G["Generazione Segmenti Sagomati: RowSegments[r] (Orizzontali) & ColSegments[c] (Verticali)"]
    G --> H["Loop per ogni Colore: Memorizza Impronta Visiva Slot 1 della Palette"]
    H --> I["Passata 1: Serpentina Orizzontale sui RowSegments con Microsecond Pacing + Edge Dwell"]
    I --> J["Passata 2: Rifinitura Bordi Verticali e Orizzontali della Sagoma"]
    J --> K{"Verifica Visiva Closed-Loop: Lo Slot 1 della Palette è cambiato?"}
    K -- "No (Pixel mancati per lag Unity)" --> L["Passata di Recupero Ortogonale (Verticale su ColSegments + Sniper Celle Bianche)"]
    L --> M["Avanzamento al Colore Successivo"]
    K -- "Sì (Colore completato al 100%)" --> M
    M --> N{"Tutti i colori completati?"}
    N -- "No" --> H
    N -- "Sì" --> O["Rilascio Mouse, Beep Completamento e Notifica Finale"]
```

---

## 2. Pipeline di Computer Vision (`VisionEngine.cs`)

### 2.1. Separazione Sfondo e Rimozione Fiocchi di Neve (Connected Components BFS)
In *Coloring Pixels* lo sfondo esterno al disegno non è nero assoluto `(0, 0, 0)`, ma grigio antracite **`RGB(20, 20, 20)`** (somma `R+G+B = 60`), mentre durante l'evento invernale cadono continuamente **fiocchi di neve bianchi (`RGB 255, 255, 255`, dimensione `~6×6` – `10×10 px`)** su tutto lo schermo.

Per evitare che i fiocchi di neve o l'HUD (`11%` in basso a sinistra e il pupazzo di neve sulla barra inferiore) falsino la calibrazione o le forme irregolari:

1. **Mascheramento HUD**:
   - L'area di scansione viene ristretta all'area client reale della finestra tramite le API Win32 `GetClientRect` e `ClientToScreen` (indipendente da scaling DPI 100%/125%/150%, bordi di Windows o modalità fullscreen).
   - Viene esclusa la fascia inferiore della palette (`17.5%` dell'altezza finestra) e il rettangolo in basso a sinistra del contatore percentuale (`10%` larghezza $\times$ `28%` altezza inferiore).
2. **Soglia Radiometrica (`DRAW_THRESH = 75`)**:
   - Ogni pixel con somma `R + G + B <= 75` (oppure dove tutti i canali sono $\le 26$) viene classificato come sfondo (`0`).
   - Qualsiasi cella del disegno — anche in *Dark Mode*, dove il corpo della cella è `RGB(54, 51, 51)` (`somma = 156`) e il numero interno è `RGB(33, 32, 31)` (`somma = 96`) — supera la soglia e viene classificata come candidato primo piano (`1`).
3. **Etichettatura Componenti Connesse (Flood-Fill BFS) + Apertura Morfologica**:
   - L'algoritmo esegue una visita in ampiezza (BFS) sulla maschera binaria per calcolare l'area in pixel di ciascuna isola connessa.
   - Tutti i blob isolati con area `< 350 px²` (come i fiocchi di neve in caduta libera, che occupano `36–100 px²`) vengono **cancellati dalla maschera**.
   - Un filtro morfologico locale scarta inoltre eventuali fiocchi di neve che si trovino esattamente a cavallo del bordo esterno del disegno (poiché sporgono per soli `6–8 px` rispetto alla parete continua del canvas).

### 2.2. Adattamento a Forme Irregolari (Es. Sagoma di un Cane, Cerchi, Buchi Interni)
Una volta ottenuto il bounding box pulito `[EdgeLeft, EdgeTop, EdgeRight, EdgeBottom]` della sagoma e le dimensioni della griglia `Colonne × Righe`:

$$\text{CellW} = \frac{\text{EdgeRight} - \text{EdgeLeft} + 1}{\text{Colonne}}, \quad \text{CellH} = \frac{\text{EdgeBottom} - \text{EdgeTop} + 1}{\text{Righe}}$$

Il centro matematico della cella $(r, c)$ (con $r \in [0, \text{Righe}-1]$ e $c \in [0, \text{Colonne}-1]$) si trova a:

$$X(c) = \text{EdgeLeft} + (c + 0.5) \times \text{CellW}, \quad Y(r) = \text{EdgeTop} + (r + 0.5) \times \text{CellH}$$

Per determinare se la cella $(r, c)$ fa parte della sagoma del disegno (ad esempio il corpo, le orecchie o le zampe di un cane) oppure è uno spazio vuoto dello sfondo:
- Il motore campiona una **matrice interna `3×3` (9 punti)** attorno a $(X(c), Y(r))$ con offset $\pm 0.25 \times \text{CellW}$ e $\pm 0.25 \times \text{CellH}$ sulla maschera depurata dai fiocchi di neve.
- Se almeno **3 dei 9 punti** appartengono alla maschera del disegno, `DrawableMask[r, c] = true`; altrimenti `false`.
- Dalla matrice `DrawableMask[r, c]` vengono estratti:
  - **`RowSegments[r]`**: lista di segmenti orizzontali contigui `[cStart .. cEnd]` per ogni riga $r$.
  - **`ColSegments[c]`**: lista di segmenti verticali contigui `[rStart .. rEnd]` per ogni colonna $c$.

In questo modo, se sulla riga $r$ ci sono le due orecchie di un cane separate da uno spazio nero centrale, `RowSegments[r]` conterrà due segmenti distinti `[c1..c2]` e `[c3..c4]`: il bot colorerà il primo orecchio, **alzerà il tasto sinistro del mouse**, salterà lo spazio vuoto, **ripremerà il tasto sinistro** sul secondo orecchio e lo colorerà fino al bordo destro.

---

## 3. Perché Non Manca Nessun Pixel (`BotEngine.cs`)

### 3.1. Il Problema del Polling Frame-by-Frame di Unity
*Coloring Pixels* è sviluppato in **Unity**, il quale legge la posizione del mouse (`Input.mousePosition`) **una sola volta per frame renderizzato** (ogni `7–16 ms` a `60–144 FPS`).
Negli script tradizionali (come AutoHotkey), l'istruzione `Sleep 1` sospende il thread per un intero tick dello scheduler di Windows (**`~15.6 ms`**): il bot muoveva quindi il cursore attraverso molteplici celle in `0.05 ms` (dentro lo stesso identico frame di Unity) per poi fermarsi per `15.6 ms`, facendo sì che Unity perdesse alcune celle intermedie o la prima cella subito dopo il `MouseDown`.

### 3.2. Soluzione 1: Temporizzazione Hardware `QueryPerformanceCounter` e Segment-Edge Dwell
In C#, `BotEngine` utilizza il contatore hardware ad alta frequenza della CPU (`Stopwatch.GetTimestamp()`) insieme a `timeBeginPeriod(1)` di `winmm.dll`:
1. **Posizionamento e Aggancio Inizio Segmento (`cStart`)**:
   - Il cursore si sposta sul centro della prima cella `cStart` del segmento, invia `MOUSEEVENTF_LEFTDOWN` via Win32 `SendInput` e **attende `6 ms`** sul posto prima di iniziare a scorrere. Questo garantisce che Unity registri il click sulla cella di bordo iniziale (es. il contorno sinistro dell'orecchio o della zampa del cane).
2. **Scorrimento Uniforme Sub-Millisecondo**:
   - Il cursore avanza cella per cella lungo il segmento con un intervallo costante in microsecondi (da `250 µs` a `1800 µs` a seconda del moltiplicatore di velocità scelto), senza mai raggruppare salti bruschi.
3. **Chiusura Fine Segmento (`cEnd`)**:
   - Raggiunta l'ultima cella `cEnd` del segmento, il cursore **attende `5 ms`** prima di inviare `MOUSEEVENTF_LEFTUP`, assicurando la colorazione del bordo finale del segmento.

### 3.3. Soluzione 2: Verifica Visiva Closed-Loop della Palette e Recupero Ortogonale
Anche a velocità estrema (`3.0x Max`), se il PC subisce un micro-stutter del sistema operativo durante una riga, Unity potrebbe saltare un frame. Per garantire il completamento al 100% di ogni colore:

1. **Cattura Impronta Slot 1 (`CapturePaletteSlot1`)**:
   - Prima di iniziare la passata del colore corrente, il bot cattura in memoria i pixel del **primo slot a sinistra nella barra della palette** (dove compaiono il numero grande del colore, es. `1`, e il contatore dei pixel rimanenti, es. `109`).
2. **Controllo Post-Passata**:
   - Al termine della passata orizzontale (`RowSegments`) e della rifinitura dei bordi, il bot cattura nuovamente lo schermo in `2 ms`:
   - In *Coloring Pixels*, non appena l'ultimo pixel del colore corrente viene colorato, **lo slot scompare dalla palette e tutti i colori successivi scalano a sinistra** (quindi lo Slot 1 cambia completamente aspetto passando da `1` a `2`).
   - Se la differenza normalizzata (MAD — *Mean Absolute Difference*) sullo Slot 1 mostra che **il colore non è cambiato** (quindi mancano ancora uno o più pixel di quel colore!), il bot attiva automaticamente la **Procedura di Recupero**:
     1. **Sniper Pass su Celle Intatte**: scansiona `DrawableMask[r, c]` alla ricerca di eventuali celle rimaste bianche (`RGB > 215`) e le clicca singolarmente.
     2. **Passata Verticale Ortogonale (`ColSegments[c]`)**: percorre la sagoma in **verticale** (dall'alto in basso e dal basso in alto lungo tutti i segmenti `ColSegments[c]`), incrociando a 90° la passata precedente fino a quando lo Slot 1 della palette non scala al colore successivo.

---

## 4. Struttura dei Componenti C# (`src/`)

| File | Responsabilità |
| :--- | :--- |
| `PixelBot.csproj` | File di progetto .NET (`net10.0-windows`, WinForms, `AllowUnsafeBlocks`, icona `assets/PixelBot.ico`) |
| `src/Program.cs` | Entry point, impostazione `PerMonitorV2` High-DPI Awareness e avvio `MainForm` |
| `src/AppConfig.cs` | Gestione configurazione e persistenza retrocompatibile su `PixelBot_Settings.ini` |
| `src/NativeMethods.cs` | Binding Win32 P/Invoke (`SendInput`, `SetCursorPos`, `RegisterHotKey`, `GetClientRect`, `ClientToScreen`, `timeBeginPeriod`) |
| `src/VisionEngine.cs` | Cattura schermo `LockBits`, filtro BFS componenti connesse anti-neve, estrazione `DrawableMask[r,c]`, `RowSegments`, `ColSegments` e verifica `PaletteSlot1` |
| `src/BotEngine.cs` | Motore di colorazione multi-passata con pacing `QueryPerformanceCounter`, Segment-Edge Dwell, verifica closed-loop e safety guard finestra attiva |
| `src/MainForm.cs` | Interfaccia grafica compatta a 2 tab (`Bot & Calibra` e `Tasti`), gestione hotkey globali (`F5`, `F3`, `Z`, `F4`, `ESC`) e Auto-Hide automatico |
