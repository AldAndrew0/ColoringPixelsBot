using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace PixelBot;

internal sealed class BotEngine
{
    private volatile bool _isRunning;
    private Thread? _workerThread;

    public bool IsRunning => _isRunning;

    public event Action<int, int, string>? ProgressChanged;
    public event Action<string, bool>? Finished;

    public void Stop()
    {
        if (!_isRunning)
            return;

        _isRunning = false;
        NativeMethods.MouseLeftUp();
    }

    public void Start(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        int numColors,
        string speedPreset,
        string colorSwitchMode,
        Keys startStopKey)
    {
        if (_isRunning)
        {
            Stop();
            return;
        }

        _isRunning = true;
        _workerThread = new Thread(() => RunLoop(analysis, gameHwnd, numColors, speedPreset, colorSwitchMode, startStopKey))
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest
        };
        _workerThread.Start();
    }

    private static void GetSpeedTimings(string speedPreset, out long subStepMicros, out long edgeDwellMicros, out long rowTurnMicros)
    {
        // Ogni cella viene attraversata con 2 micro-passi interni diagonali (subStepMicros per micro-passo).
        // Questo raddoppia la densità di campionamento di Unity dentro ogni cella senza perdere velocità.
        switch (speedPreset)
        {
            case "0.50x (Lento)":
                subStepMicros   = 950;
                edgeDwellMicros = 8500;
                rowTurnMicros   = 11000;
                break;
            case "0.75x":
                subStepMicros   = 600;
                edgeDwellMicros = 7000;
                rowTurnMicros   = 8500;
                break;
            case "1.25x":
                subStepMicros   = 290;
                edgeDwellMicros = 5000;
                rowTurnMicros   = 5500;
                break;
            case "1.50x":
                subStepMicros   = 220;
                edgeDwellMicros = 4500;
                rowTurnMicros   = 4500;
                break;
            case "2.0x":
                subStepMicros   = 160;
                edgeDwellMicros = 3800;
                rowTurnMicros   = 3800;
                break;
            case "3.0x (Max)":
                subStepMicros   = 110;
                edgeDwellMicros = 3200;
                rowTurnMicros   = 3000;
                break;
            default: // "1.0x (Originale)"
                subStepMicros   = 380;
                edgeDwellMicros = 6000;
                rowTurnMicros   = 7000;
                break;
        }
    }

    private bool CheckSafetyAndKeys(IntPtr gameHwnd)
    {
        if (!_isRunning)
            return false;

        if (NativeMethods.IsKeyDown(Keys.Escape))
        {
            _isRunning = false;
            NativeMethods.MouseLeftUp();
            Finished?.Invoke("🛑 Stop di emergenza (ESC)", false);
            return false;
        }

        if (gameHwnd != IntPtr.Zero && NativeMethods.GetForegroundWindow() != gameHwnd)
        {
            _isRunning = false;
            NativeMethods.MouseLeftUp();
            Finished?.Invoke("⚠️ Pausa: finestra di gioco non più attiva", false);
            return false;
        }

        return true;
    }

    private void RunLoop(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        int numColors,
        string speedPreset,
        string colorSwitchMode,
        Keys startStopKey)
    {
        GetSpeedTimings(speedPreset, out long subStepMicros, out long edgeDwellMicros, out long rowTurnMicros);

        try
        {
            if (gameHwnd != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(gameHwnd);
                Thread.Sleep(60);
            }

            for (int colorIdx = 1; colorIdx <= numColors; colorIdx++)
            {
                if (!CheckSafetyAndKeys(gameHwnd))
                    return;

                ProgressChanged?.Invoke(colorIdx, numColors, $"🎨 Colore {colorIdx} / {numColors}");

                // Cattura l'impronta visiva del primo slot nella barra palette prima di iniziare la passata
                byte[]? slotBefore = VisionEngine.CapturePaletteSlot1Fingerprint(analysis.ClientScreenRect);

                // ────────────────────────────────────────────────────────────────
                // FASE 1: Serpentina Orizzontale Sub-Cella (2 punti diagonali per cella)
                // Evita il filo morto di 1px della griglia e garantisce 2 pacchetti
                // hardware SendInput dentro il corpo attivo di ogni singola cella.
                // ────────────────────────────────────────────────────────────────
                if (!ExecuteHorizontalSegmentsPass(analysis, gameHwnd, subStepMicros, edgeDwellMicros, rowTurnMicros, yBias: 0.0))
                    return;

                // ────────────────────────────────────────────────────────────────
                // FASE 2: Rifinitura Bordi Verticali e Orizzontali della Sagoma
                // ────────────────────────────────────────────────────────────────
                if (!ExecutePerimeterRefinementPass(analysis, gameHwnd, subStepMicros, edgeDwellMicros))
                    return;

                // ────────────────────────────────────────────────────────────────
                // FASE 3: Verifica Visiva Closed-Loop Multi-Stadio
                // Se lo Slot 1 della palette non è ancora scalato al colore successivo,
                // esegue fino a 2 passate di recupero con angoli e offset diversi.
                // ────────────────────────────────────────────────────────────────
                NativeMethods.WaitMicroseconds(20000);
                byte[]? slotAfter = VisionEngine.CapturePaletteSlot1Fingerprint(analysis.ClientScreenRect);

                if (!VisionEngine.HasPaletteSlot1Changed(slotBefore, slotAfter))
                {
                    // Stadio Recupero 1: Sniper sulle celle bianche rimaste + Passata Verticale Ortogonale
                    ProgressChanged?.Invoke(colorIdx, numColors, $"🔍 Precisione 1/2 Colore {colorIdx}/{numColors}...");
                    var untouched = VisionEngine.FindUntouchedBrightCells(analysis);
                    if (untouched.Count > 0 && untouched.Count <= 300)
                    {
                        foreach (Point pt in untouched)
                        {
                            if (!CheckSafetyAndKeys(gameHwnd))
                                return;
                            NativeMethods.MoveCursorHardware(pt.X, pt.Y);
                            NativeMethods.MouseLeftDown();
                            NativeMethods.WaitMicroseconds(edgeDwellMicros);
                            NativeMethods.MouseLeftUp();
                            NativeMethods.WaitMicroseconds(1500);
                        }
                    }

                    NativeMethods.WaitMicroseconds(15000);
                    slotAfter = VisionEngine.CapturePaletteSlot1Fingerprint(analysis.ClientScreenRect);

                    if (!VisionEngine.HasPaletteSlot1Changed(slotBefore, slotAfter))
                    {
                        if (!ExecuteVerticalSegmentsPass(analysis, gameHwnd, subStepMicros, edgeDwellMicros, rowTurnMicros))
                            return;

                        NativeMethods.WaitMicroseconds(20000);
                        slotAfter = VisionEngine.CapturePaletteSlot1Fingerprint(analysis.ClientScreenRect);

                        // Stadio Recupero 2: Se ancora manca 1 pixel ostinato vicino a un bordo riga,
                        // esegue una passata orizzontale con offset verticale +0.20*CellHeight
                        if (!VisionEngine.HasPaletteSlot1Changed(slotBefore, slotAfter))
                        {
                            ProgressChanged?.Invoke(colorIdx, numColors, $"🔍 Precisione 2/2 Colore {colorIdx}/{numColors}...");
                            if (!ExecuteHorizontalSegmentsPass(analysis, gameHwnd, subStepMicros + 150, edgeDwellMicros + 1500, rowTurnMicros, yBias: 0.18))
                                return;
                        }
                    }
                }

                if (_isRunning && colorIdx < numColors)
                {
                    AdvanceToNextColor(colorSwitchMode);
                }
            }

            NativeMethods.MouseLeftUp();
            if (_isRunning)
            {
                _isRunning = false;
                Finished?.Invoke("✅ Completato! (Premi F4 per il pannello)", true);
            }
        }
        finally
        {
            NativeMethods.MouseLeftUp();
            _isRunning = false;
        }
    }

    /// <summary>
    /// Attraversa ogni cella (r, c) visitando 2 punti interni diagonali:
    /// (-0.18, -0.16 + yBias) e (+0.18, +0.16 + yBias).
    /// In questo modo:
    /// 1. Il cursore non corre mai sopra la linea nera di separazione tra due righe.
    /// 2. Unity riceve 2 pacchetti hardware SendInput dentro il quadrato attivo di ogni cella.
    /// </summary>
    private static void SweepCellSubPointsHorizontal(
        CanvasAnalysisResult analysis,
        int r,
        int c,
        int dir,
        double yBias,
        long subStepMicros)
    {
        double fx1 = dir == 1 ? -0.18 :  0.18;
        double fx2 = dir == 1 ?  0.18 : -0.18;
        double fy1 = Math.Clamp(-0.15 + yBias, -0.32, 0.32);
        double fy2 = Math.Clamp( 0.15 + yBias, -0.32, 0.32);

        Point p1 = analysis.GetCellScreenSubPoint(r, c, fx1, fy1);
        NativeMethods.MoveCursorHardware(p1.X, p1.Y);
        NativeMethods.WaitMicroseconds(subStepMicros);

        Point p2 = analysis.GetCellScreenSubPoint(r, c, fx2, fy2);
        NativeMethods.MoveCursorHardware(p2.X, p2.Y);
        NativeMethods.WaitMicroseconds(subStepMicros);
    }

    private static void SweepCellSubPointsVertical(
        CanvasAnalysisResult analysis,
        int r,
        int c,
        int dir,
        long subStepMicros)
    {
        double fy1 = dir == 1 ? -0.18 :  0.18;
        double fy2 = dir == 1 ?  0.18 : -0.18;

        Point p1 = analysis.GetCellScreenSubPoint(r, c, -0.15, fy1);
        NativeMethods.MoveCursorHardware(p1.X, p1.Y);
        NativeMethods.WaitMicroseconds(subStepMicros);

        Point p2 = analysis.GetCellScreenSubPoint(r, c,  0.15, fy2);
        NativeMethods.MoveCursorHardware(p2.X, p2.Y);
        NativeMethods.WaitMicroseconds(subStepMicros);
    }

    private bool ExecuteHorizontalSegmentsPass(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        long subStepMicros,
        long edgeDwellMicros,
        long rowTurnMicros,
        double yBias)
    {
        int dir = 1;
        bool inDrag = false;

        try
        {
            for (int r = 0; r < analysis.Rows; r++)
            {
                if (!CheckSafetyAndKeys(gameHwnd))
                    return false;

                var segs = analysis.RowSegments[r];
                if (segs.Count == 0)
                    continue;

                if (dir == 1)
                {
                    for (int s = 0; s < segs.Count; s++)
                    {
                        if (!CheckSafetyAndKeys(gameHwnd))
                            return false;

                        GridSegment seg = segs[s];
                        Point pStart = analysis.GetCellScreenSubPoint(r, seg.Start, -0.20, yBias);

                        NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int c = seg.Start; c <= seg.End; c++)
                        {
                            if (!_isRunning) return false;
                            SweepCellSubPointsHorizontal(analysis, r, c, 1, yBias, subStepMicros);
                        }

                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        // Rilascia il click a fine segmento quando la riga è divisa in più parti (es. orecchie/zampe)
                        if (segs.Count > 1)
                        {
                            NativeMethods.MouseLeftUp();
                            inDrag = false;
                        }
                    }
                }
                else
                {
                    for (int s = segs.Count - 1; s >= 0; s--)
                    {
                        if (!CheckSafetyAndKeys(gameHwnd))
                            return false;

                        GridSegment seg = segs[s];
                        Point pStart = analysis.GetCellScreenSubPoint(r, seg.End, 0.20, yBias);

                        NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int c = seg.End; c >= seg.Start; c--)
                        {
                            if (!_isRunning) return false;
                            SweepCellSubPointsHorizontal(analysis, r, c, -1, yBias, subStepMicros);
                        }

                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        if (segs.Count > 1)
                        {
                            NativeMethods.MouseLeftUp();
                            inDrag = false;
                        }
                    }
                }

                NativeMethods.WaitMicroseconds(rowTurnMicros);
                dir = -dir;
            }
            return true;
        }
        finally
        {
            if (inDrag)
                NativeMethods.MouseLeftUp();
        }
    }

    private bool ExecuteVerticalSegmentsPass(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        long subStepMicros,
        long edgeDwellMicros,
        long colTurnMicros)
    {
        int dir = 1;
        bool inDrag = false;

        try
        {
            for (int c = 0; c < analysis.Cols; c++)
            {
                if (!CheckSafetyAndKeys(gameHwnd))
                    return false;

                var segs = analysis.ColSegments[c];
                if (segs.Count == 0)
                    continue;

                if (dir == 1)
                {
                    for (int s = 0; s < segs.Count; s++)
                    {
                        if (!CheckSafetyAndKeys(gameHwnd))
                            return false;

                        GridSegment seg = segs[s];
                        Point pStart = analysis.GetCellScreenSubPoint(seg.Start, c, 0.0, -0.20);

                        NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int r = seg.Start; r <= seg.End; r++)
                        {
                            if (!_isRunning) return false;
                            SweepCellSubPointsVertical(analysis, r, c, 1, subStepMicros);
                        }

                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        if (segs.Count > 1)
                        {
                            NativeMethods.MouseLeftUp();
                            inDrag = false;
                        }
                    }
                }
                else
                {
                    for (int s = segs.Count - 1; s >= 0; s--)
                    {
                        if (!CheckSafetyAndKeys(gameHwnd))
                            return false;

                        GridSegment seg = segs[s];
                        Point pStart = analysis.GetCellScreenSubPoint(seg.End, c, 0.0, 0.20);

                        NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int r = seg.End; r >= seg.Start; r--)
                        {
                            if (!_isRunning) return false;
                            SweepCellSubPointsVertical(analysis, r, c, -1, subStepMicros);
                        }

                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        if (segs.Count > 1)
                        {
                            NativeMethods.MouseLeftUp();
                            inDrag = false;
                        }
                    }
                }

                NativeMethods.WaitMicroseconds(colTurnMicros);
                dir = -dir;
            }
            return true;
        }
        finally
        {
            if (inDrag)
                NativeMethods.MouseLeftUp();
        }
    }

    private bool ExecutePerimeterRefinementPass(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        long subStepMicros,
        long edgeDwellMicros)
    {
        int borderColCount = Math.Min(4, analysis.Cols / 2);
        var borderCols = new List<int>();
        for (int i = 0; i < borderColCount; i++) borderCols.Add(i);
        for (int i = 0; i < borderColCount; i++) borderCols.Add(analysis.Cols - 1 - i);

        foreach (int c in borderCols)
        {
            if (!CheckSafetyAndKeys(gameHwnd))
                return false;

            foreach (GridSegment seg in analysis.ColSegments[c])
            {
                Point pStart = analysis.GetCellScreenSubPoint(seg.Start, c, 0.0, -0.18);
                NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                NativeMethods.MouseLeftDown();
                NativeMethods.WaitMicroseconds(edgeDwellMicros);

                for (int r = seg.Start; r <= seg.End; r++)
                {
                    if (!_isRunning) { NativeMethods.MouseLeftUp(); return false; }
                    SweepCellSubPointsVertical(analysis, r, c, 1, subStepMicros);
                }

                NativeMethods.WaitMicroseconds(edgeDwellMicros);
                NativeMethods.MouseLeftUp();
            }
        }

        int borderRowCount = Math.Min(4, analysis.Rows / 2);
        var borderRows = new List<int>();
        for (int i = 0; i < borderRowCount; i++) borderRows.Add(i);
        for (int i = 0; i < borderRowCount; i++) borderRows.Add(analysis.Rows - 1 - i);

        foreach (int r in borderRows)
        {
            if (!CheckSafetyAndKeys(gameHwnd))
                return false;

            foreach (GridSegment seg in analysis.RowSegments[r])
            {
                Point pStart = analysis.GetCellScreenSubPoint(r, seg.Start, -0.18, 0.0);
                NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
                NativeMethods.MouseLeftDown();
                NativeMethods.WaitMicroseconds(edgeDwellMicros);

                for (int c = seg.Start; c <= seg.End; c++)
                {
                    if (!_isRunning) { NativeMethods.MouseLeftUp(); return false; }
                    SweepCellSubPointsHorizontal(analysis, r, c, 1, 0.0, subStepMicros);
                }

                NativeMethods.WaitMicroseconds(edgeDwellMicros);
                NativeMethods.MouseLeftUp();
            }
        }

        return true;
    }

    private static void AdvanceToNextColor(string mode)
    {
        if (mode == "Rotellina Giù")
        {
            NativeMethods.MouseWheel(-120);
            Thread.Sleep(35);
        }
        else if (mode == "Rotellina Su")
        {
            NativeMethods.MouseWheel(120);
            Thread.Sleep(35);
        }
        else if (mode == "Freccia Destra")
        {
            NativeMethods.SendKeyPress(Keys.Right);
            Thread.Sleep(35);
        }
    }
}
