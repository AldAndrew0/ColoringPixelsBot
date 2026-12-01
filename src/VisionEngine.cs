using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PixelBot;

internal readonly record struct GridSegment(int Start, int End);

internal sealed class CanvasAnalysisResult
{
    public Rectangle ClientScreenRect { get; init; }
    public Rectangle CanvasScreenBounds { get; init; }
    public int Cols { get; init; }
    public int Rows { get; init; }
    public double CellWidth { get; init; }
    public double CellHeight { get; init; }
    public Point FirstCellCenter { get; init; }
    public Point LastCellCenter { get; init; }
    public bool[,] DrawableMask { get; init; } = new bool[0, 0];
    public List<GridSegment>[] RowSegments { get; init; } = Array.Empty<List<GridSegment>>();
    public List<GridSegment>[] ColSegments { get; init; } = Array.Empty<List<GridSegment>>();
    public int TotalDrawableCells { get; init; }

    public Point GetCellScreenCenter(int r, int c)
    {
        int x = (int)Math.Round(CanvasScreenBounds.Left + (c + 0.5) * CellWidth);
        int y = (int)Math.Round(CanvasScreenBounds.Top  + (r + 0.5) * CellHeight);
        return new Point(x, y);
    }

    /// <summary>
    /// Ritorna una posizione sub-cella con offset frazionario (fx, fy in [-0.30, +0.30]).
    /// Permette al cursore di campionare più punti interni alla stessa cella,
    /// evitando di scorrere sul bordo morto di 1px tra due righe o colonne.
    /// </summary>
    public Point GetCellScreenSubPoint(int r, int c, double fx, double fy)
    {
        int x = (int)Math.Round(CanvasScreenBounds.Left + (c + 0.5 + fx) * CellWidth);
        int y = (int)Math.Round(CanvasScreenBounds.Top  + (r + 0.5 + fy) * CellHeight);
        return new Point(x, y);
    }
}

/// <summary>
/// Motore di Computer Vision basato su LockBits, Connected-Component Labeling (Flood-Fill BFS)
/// e filtraggio morfologico per:
/// 1. Ignorare lo sfondo grigio antracite RGB(20,20,20), tutti i fiocchi di neve e l'HUD ("11%", palette, pupazzo).
/// 2. Rilevare automaticamente qualsiasi forma (quadrati, rettangoli, sagoma di un cane, personaggi, buchi interni).
/// 3. Costruire i segmenti orizzontali e verticali della sagoma e verificare il completamento del colore nella palette.
/// </summary>
internal static class VisionEngine
{
    // Lo sfondo di Coloring Pixels è RGB(20,20,20) → somma RGB = 60.
    // Qualsiasi cella del disegno (anche in Dark Mode, RGB 54,51,51 = 156; cifre 33,32,31 = 96) ha somma > 75.
    public const int BackgroundSumThreshold = 75;

    // Area minima in pixel (su griglia 2x downsample, quindi 1 unità = 4 px²) per distinguere una parte del disegno
    // dai fiocchi di neve dell'evento invernale (~8x8 px = 64 px² → ~16 unità 2x).
    private const int MinComponentDownsampledArea = 95; // ~380 px² reali

    public static byte[] CaptureRegionBgra(Rectangle screenRect, out int width, out int height, out int stride)
    {
        width  = Math.Max(1, screenRect.Width);
        height = Math.Max(1, screenRect.Height);

        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(screenRect.Left, screenRect.Top, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
        }

        BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            stride = Math.Abs(data.Stride);
            byte[] buf = new byte[stride * height];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);
            return buf;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static int GetPixelSum(byte[] bgra, int stride, int width, int height, int x, int y)
    {
        if (x < 0) x = 0; else if (x >= width) x = width - 1;
        if (y < 0) y = 0; else if (y >= height) y = height - 1;

        int idx = y * stride + (x << 2);
        return bgra[idx] + bgra[idx + 1] + bgra[idx + 2];
    }

    public static bool TryAnalyzeCanvas(IntPtr gameHwnd, int cols, int rows, out CanvasAnalysisResult? result, out string errorMsg)
    {
        result = null;
        errorMsg = string.Empty;

        if (!NativeMethods.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
        {
            errorMsg = "Finestra di Coloring Pixels non trovata o minimizzata.";
            return false;
        }

        int cw = clientRect.Width;
        int ch = clientRect.Height;

        // Area utile di ricerca: esclude la barra della palette in basso (+ pupazzo di neve ~17.5% di CH)
        int marginSide = Math.Max(16, (int)Math.Round(cw * 0.015));
        int marginTop  = Math.Max(16, (int)Math.Round(ch * 0.025));
        int marginBot  = Math.Max(165, (int)Math.Round(ch * 0.175));

        int searchLeft = clientRect.Left + marginSide;
        int searchTop  = clientRect.Top  + marginTop;
        int searchW    = cw - marginSide * 2;
        int searchH    = ch - marginTop - marginBot;

        if (searchW < 100 || searchH < 100)
        {
            errorMsg = "Area di gioco troppo piccola per la calibrazione.";
            return false;
        }

        var searchRect = new Rectangle(searchLeft, searchTop, searchW, searchH);
        byte[] bgra = CaptureRegionBgra(searchRect, out int w, out int h, out int stride);

        // Coordinate locali del riquadro percentuale ("11%") in basso a sinistra da escludere
        int hudLeftMaxX = (int)Math.Round(cw * 0.11) - marginSide;
        int hudLeftMinY = (int)Math.Round(ch * 0.72) - marginTop;

        // ────────────────────────────────────────────────────────────────────────
        // FASE 1: Maschera binaria su griglia 2x downsampled + Flood-Fill BFS
        // Elimina tutti i fiocchi di neve in caduta libera (componenti < 380 px²)
        // ────────────────────────────────────────────────────────────────────────
        int dw = (w + 1) / 2;
        int dh = (h + 1) / 2;
        bool[] fgDown = new bool[dw * dh];

        for (int dy = 0; dy < dh; dy++)
        {
            int py = Math.Min(h - 1, dy * 2);
            int rowOff = py * stride;
            for (int dx = 0; dx < dw; dx++)
            {
                int px = Math.Min(w - 1, dx * 2);
                if (px < hudLeftMaxX && py > hudLeftMinY)
                    continue;

                int idx = rowOff + (px << 2);
                int sum = bgra[idx] + bgra[idx + 1] + bgra[idx + 2];
                if (sum > BackgroundSumThreshold)
                {
                    fgDown[dy * dw + dx] = true;
                }
            }
        }

        int[] compId = new int[dw * dh];
        var compAreas = new List<int> { 0 }; // 1-indexed
        var queue = new Queue<int>(4096);
        int currentComp = 0;

        for (int i = 0; i < fgDown.Length; i++)
        {
            if (!fgDown[i] || compId[i] != 0)
                continue;

            currentComp++;
            int area = 0;
            compId[i] = currentComp;
            queue.Enqueue(i);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                area++;

                int cx = cur % dw;
                int cy = cur / dw;

                // 4-vicini
                if (cx > 0)
                {
                    int n = cur - 1;
                    if (fgDown[n] && compId[n] == 0) { compId[n] = currentComp; queue.Enqueue(n); }
                }
                if (cx + 1 < dw)
                {
                    int n = cur + 1;
                    if (fgDown[n] && compId[n] == 0) { compId[n] = currentComp; queue.Enqueue(n); }
                }
                if (cy > 0)
                {
                    int n = cur - dw;
                    if (fgDown[n] && compId[n] == 0) { compId[n] = currentComp; queue.Enqueue(n); }
                }
                if (cy + 1 < dh)
                {
                    int n = cur + dw;
                    if (fgDown[n] && compId[n] == 0) { compId[n] = currentComp; queue.Enqueue(n); }
                }
            }
            compAreas.Add(area);
        }

        // Mantieni solo le componenti connesse che superano la dimensione dei fiocchi di neve
        bool[] validComp = new bool[compAreas.Count];
        int maxArea = 0;
        for (int c = 1; c < compAreas.Count; c++)
        {
            if (compAreas[c] > maxArea)
                maxArea = compAreas[c];
            if (compAreas[c] >= MinComponentDownsampledArea)
                validComp[c] = true;
        }

        if (maxArea < MinComponentDownsampledArea)
        {
            errorMsg = "Canvas non trovato! Assicurati che un livello sia aperto e visibile.";
            return false;
        }

        // Pulisci fgDown tenendo solo i componenti validi del disegno
        for (int i = 0; i < fgDown.Length; i++)
        {
            int cid = compId[i];
            if (cid == 0 || !validComp[cid])
                fgDown[i] = false;
        }

        // ────────────────────────────────────────────────────────────────────────
        // FASE 2: Apertura Morfologica / Densità Locale per ignorare fiocchi di neve
        // attaccati al bordo esterno del disegno e trovare il Bounding Box a 1px
        // ────────────────────────────────────────────────────────────────────────
        bool IsCleanForegroundAtFullRes(int x, int y)
        {
            if (x < 0 || x >= w || y < 0 || y >= h)
                return false;
            if (x < hudLeftMaxX && y > hudLeftMinY)
                return false;

            int dx = x / 2;
            int dy = y / 2;
            if (!fgDown[dy * dw + dx])
                return false;

            return GetPixelSum(bgra, stride, w, h, x, y) > BackgroundSumThreshold;
        }

        // Un pixel sul bordo esterno della sagoma (anche la punta di un orecchio o di una zampa di un cane)
        // ha continuità strutturale (>= 12 dei 25 punti in un intorno 20x20 appartenenti alla componente del disegno),
        // mentre un fiocco di neve (8x8 px) che sporge dal bordo ha densità molto inferiore.
        bool IsSolidCanvasStructure(int x, int y)
        {
            if (!IsCleanForegroundAtFullRes(x, y))
                return false;

            int count = 0;
            for (int oy = -12; oy <= 12; oy += 6)
            {
                for (int ox = -12; ox <= 12; ox += 6)
                {
                    if (IsCleanForegroundAtFullRes(x + ox, y + oy))
                        count++;
                }
            }
            return count >= 10;
        }

        int minX = w, maxX = -1, minY = h, maxY = -1;

        for (int y = 0; y < h; y += 2)
        {
            for (int x = 0; x < w; x += 2)
            {
                if (IsSolidCanvasStructure(x, y))
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX <= minX + 20 || maxY <= minY + 20)
        {
            errorMsg = "Impossibile determinare i bordi della sagoma del disegno.";
            return false;
        }

        // Raffinamento esatto a 1px sui 4 lati del bounding box della sagoma
        // Top (minY)
        for (int y = Math.Max(0, minY - 4); y <= minY + 2; y++)
        {
            bool found = false;
            for (int x = minX; x <= maxX; x++)
            {
                if (IsCleanForegroundAtFullRes(x, y) &&
                    IsCleanForegroundAtFullRes(x, y + 10) &&
                    (IsCleanForegroundAtFullRes(x - 8, y) || IsCleanForegroundAtFullRes(x + 8, y)))
                {
                    minY = y;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }

        // Bottom (maxY)
        for (int y = Math.Min(h - 1, maxY + 4); y >= maxY - 2; y--)
        {
            bool found = false;
            for (int x = minX; x <= maxX; x++)
            {
                if (IsCleanForegroundAtFullRes(x, y) &&
                    IsCleanForegroundAtFullRes(x, y - 10) &&
                    (IsCleanForegroundAtFullRes(x - 8, y) || IsCleanForegroundAtFullRes(x + 8, y)))
                {
                    maxY = y;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }

        // Left (minX)
        for (int x = Math.Max(0, minX - 4); x <= minX + 2; x++)
        {
            bool found = false;
            for (int y = minY; y <= maxY; y++)
            {
                if (IsCleanForegroundAtFullRes(x, y) &&
                    IsCleanForegroundAtFullRes(x + 10, y) &&
                    (IsCleanForegroundAtFullRes(x, y - 8) || IsCleanForegroundAtFullRes(x, y + 8)))
                {
                    minX = x;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }

        // Right (maxX)
        for (int x = Math.Min(w - 1, maxX + 4); x >= maxX - 2; x--)
        {
            bool found = false;
            for (int y = minY; y <= maxY; y++)
            {
                if (IsCleanForegroundAtFullRes(x, y) &&
                    IsCleanForegroundAtFullRes(x - 10, y) &&
                    (IsCleanForegroundAtFullRes(x, y - 8) || IsCleanForegroundAtFullRes(x, y + 8)))
                {
                    maxX = x;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }

        // ────────────────────────────────────────────────────────────────────────
        // FASE 3: Costruzione Matrice 2D Adattiva per Forme Irregolari (es. Cane)
        // Campiona una griglia 3x3 (9 punti interni) per ogni cella (r, c)
        // ────────────────────────────────────────────────────────────────────────
        int canvasW = maxX - minX + 1;
        int canvasH = maxY - minY + 1;
        double cellW = (double)canvasW / cols;
        double cellH = (double)canvasH / rows;

        bool[,] drawableMask = new bool[rows, cols];
        int totalDrawable = 0;

        double offX = Math.Max(1.0, cellW * 0.25);
        double offY = Math.Max(1.0, cellH * 0.25);

        for (int r = 0; r < rows; r++)
        {
            double cy = minY + (r + 0.5) * cellH;
            for (int c = 0; c < cols; c++)
            {
                double cx = minX + (c + 0.5) * cellW;
                int hits = 0;

                for (int sy = -1; sy <= 1; sy++)
                {
                    int py = (int)Math.Round(cy + sy * offY);
                    for (int sx = -1; sx <= 1; sx++)
                    {
                        int px = (int)Math.Round(cx + sx * offX);
                        if (IsCleanForegroundAtFullRes(px, py))
                            hits++;
                    }
                }

                // Se almeno 3 dei 9 punti interni della cella appartengono alla sagoma (e non alla neve/sfondo)
                if (hits >= 3)
                {
                    drawableMask[r, c] = true;
                    totalDrawable++;
                }
            }
        }

        // Fallback di sicurezza: se nessuna cella risultasse attiva, attiva tutta la griglia
        if (totalDrawable == 0)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    drawableMask[r, c] = true;
            totalDrawable = rows * cols;
        }

        // Costruisci i segmenti orizzontali contigui RowSegments[r]
        var rowSegments = new List<GridSegment>[rows];
        for (int r = 0; r < rows; r++)
        {
            var segs = new List<GridSegment>();
            bool inSeg = false;
            int segStart = 0;

            for (int c = 0; c < cols; c++)
            {
                if (drawableMask[r, c])
                {
                    if (!inSeg)
                    {
                        inSeg = true;
                        segStart = c;
                    }
                }
                else if (inSeg)
                {
                    segs.Add(new GridSegment(segStart, c - 1));
                    inSeg = false;
                }
            }
            if (inSeg)
                segs.Add(new GridSegment(segStart, cols - 1));

            rowSegments[r] = segs;
        }

        // Costruisci i segmenti verticali contigui ColSegments[c] (per rifinitura e recupero ortogonale)
        var colSegments = new List<GridSegment>[cols];
        for (int c = 0; c < cols; c++)
        {
            var segs = new List<GridSegment>();
            bool inSeg = false;
            int segStart = 0;

            for (int r = 0; r < rows; r++)
            {
                if (drawableMask[r, c])
                {
                    if (!inSeg)
                    {
                        inSeg = true;
                        segStart = r;
                    }
                }
                else if (inSeg)
                {
                    segs.Add(new GridSegment(segStart, r - 1));
                    inSeg = false;
                }
            }
            if (inSeg)
                segs.Add(new GridSegment(segStart, rows - 1));

            colSegments[c] = segs;
        }

        var canvasScreenRect = new Rectangle(searchLeft + minX, searchTop + minY, canvasW, canvasH);
        var firstCenter = new Point(
            (int)Math.Round(canvasScreenRect.Left + 0.5 * cellW),
            (int)Math.Round(canvasScreenRect.Top  + 0.5 * cellH));
        var lastCenter = new Point(
            (int)Math.Round(canvasScreenRect.Left + (cols - 0.5) * cellW),
            (int)Math.Round(canvasScreenRect.Top  + (rows - 0.5) * cellH));

        result = new CanvasAnalysisResult
        {
            ClientScreenRect   = clientRect,
            CanvasScreenBounds = canvasScreenRect,
            Cols               = cols,
            Rows               = rows,
            CellWidth          = cellW,
            CellHeight         = cellH,
            FirstCellCenter    = firstCenter,
            LastCellCenter     = lastCenter,
            DrawableMask       = drawableMask,
            RowSegments        = rowSegments,
            ColSegments        = colSegments,
            TotalDrawableCells = totalDrawable
        };
        return true;
    }

    /// <summary>
    /// Cattura l'impronta visiva del numero colore nel primo slot della barra palette in basso.
    /// Quando un colore viene completato al 100%, lo slot scompare e i colori successivi scalano a sinistra,
    /// modificando l'impronta dello Slot 1.
    /// </summary>
    public static byte[]? CapturePaletteSlot1Fingerprint(Rectangle clientScreenRect)
    {
        try
        {
            int x = clientScreenRect.Left + (int)Math.Round(clientScreenRect.Width  * 0.092);
            int y = clientScreenRect.Top  + (int)Math.Round(clientScreenRect.Height * 0.905);
            int w = Math.Max(16, (int)Math.Round(clientScreenRect.Width  * 0.040));
            int h = Math.Max(16, (int)Math.Round(clientScreenRect.Height * 0.050));

            return CaptureRegionBgra(new Rectangle(x, y, w, h), out _, out _, out _);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Confronta due impronte dello Slot 1 della palette e restituisce true se il colore è cambiato (completato).
    /// </summary>
    public static bool HasPaletteSlot1Changed(byte[]? before, byte[]? after)
    {
        if (before == null || after == null || before.Length != after.Length || before.Length == 0)
            return true;

        long diffSum = 0;
        int samples = 0;
        for (int i = 0; i < before.Length; i += 4)
        {
            diffSum += Math.Abs(before[i]     - after[i]);
            diffSum += Math.Abs(before[i + 1] - after[i + 1]);
            diffSum += Math.Abs(before[i + 2] - after[i + 2]);
            samples += 3;
        }

        double mad = (double)diffSum / Math.Max(1, samples);
        return mad > 6.5;
    }

    /// <summary>
    /// Individua eventuali celle della sagoma rimaste bianche/intatte (RGB > 210) dopo una passata,
    /// escludendo i fiocchi di neve grazie alla verifica dei bordi della cella.
    /// </summary>
    public static List<Point> FindUntouchedBrightCells(CanvasAnalysisResult analysis)
    {
        var missedCenters = new List<Point>();
        try
        {
            Rectangle bounds = analysis.CanvasScreenBounds;
            byte[] bgra = CaptureRegionBgra(bounds, out int w, out int h, out int stride);

            for (int r = 0; r < analysis.Rows; r++)
            {
                int py = (int)Math.Round((r + 0.5) * analysis.CellHeight);
                for (int c = 0; c < analysis.Cols; c++)
                {
                    if (!analysis.DrawableMask[r, c])
                        continue;

                    int px = (int)Math.Round((c + 0.5) * analysis.CellWidth);
                    int dx = Math.Max(1, (int)Math.Round(analysis.CellWidth * 0.22));
                    int dy = Math.Max(1, (int)Math.Round(analysis.CellHeight * 0.22));

                    // Una cella non toccata dal pennello ha sfondo bianco brillante nei 4 quadranti attorno al numero
                    int brightQuad = 0;
                    if (GetPixelSum(bgra, stride, w, h, px - dx, py - dy) > 610) brightQuad++;
                    if (GetPixelSum(bgra, stride, w, h, px + dx, py - dy) > 610) brightQuad++;
                    if (GetPixelSum(bgra, stride, w, h, px - dx, py + dy) > 610) brightQuad++;
                    if (GetPixelSum(bgra, stride, w, h, px + dx, py + dy) > 610) brightQuad++;

                    if (brightQuad >= 3)
                    {
                        missedCenters.Add(analysis.GetCellScreenCenter(r, c));
                    }
                }
            }
        }
        catch
        {
            // Ignora errori di cattura transitori
        }
        return missedCenters;
    }
}
