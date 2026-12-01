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
            Priority = ThreadPriority.AboveNormal
        };
        _workerThread.Start();
    }

    private static void GetSpeedTimings(string speedPreset, out long stepMicros, out long edgeDwellMicros, out long rowTurnMicros)
    {
        // Temporizzazioni al microsecondo calibrate sul polling frame-by-frame di Unity (60-144 FPS)
        switch (speedPreset)
        {
            case "0.50x (Lento)":
                stepMicros      = 1800;
                edgeDwellMicros = 8000;
                rowTurnMicros   = 12000;
                break;
            case "0.75x":
                stepMicros      = 1100;
                edgeDwellMicros = 6500;
                rowTurnMicros   = 9000;
                break;
            case "1.25x":
                stepMicros      = 500;
                edgeDwellMicros = 4500;
                rowTurnMicros   = 6000;
                break;
            case "1.50x":
                stepMicros      = 380;
                edgeDwellMicros = 4000;
                rowTurnMicros   = 5000;
                break;
            case "2.0x":
                stepMicros      = 260;
                edgeDwellMicros = 3500;
                rowTurnMicros   = 4000;
                break;
            case "3.0x (Max)":
                stepMicros      = 160;
                edgeDwellMicros = 2800;
                rowTurnMicros   = 3000;
                break;
            default: // "1.0x (Originale)"
                stepMicros      = 700;
                edgeDwellMicros = 5500;
                rowTurnMicros   = 7500;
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
        GetSpeedTimings(speedPreset, out long stepMicros, out long edgeDwellMicros, out long rowTurnMicros);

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
                // FASE 1: Serpentina Orizzontale sui Segmenti della Sagoma (RowSegments)
                // Con Segment-Edge Dwell su inizio e fine di ogni segmento (es. orecchie/zampe)
                // ────────────────────────────────────────────────────────────────
                if (!ExecuteHorizontalSegmentsPass(analysis, gameHwnd, stepMicros, edgeDwellMicros, rowTurnMicros))
                    return;

                // ────────────────────────────────────────────────────────────────
                // FASE 2: Rifinitura Bordi Verticali e Orizzontali Esterni della Sagoma
                // ────────────────────────────────────────────────────────────────
                if (!ExecutePerimeterRefinementPass(analysis, gameHwnd, stepMicros, edgeDwellMicros))
                    return;

                // ────────────────────────────────────────────────────────────────
                // FASE 3: Verifica Visiva Closed-Loop (Sniper Pass + Recupero Ortogonale)
                // Controlla se sono rimaste celle bianche intatte o se lo Slot 1 della palette
                // non è ancora scalato al colore successivo per colpa di un frame drop di Unity
                // ────────────────────────────────────────────────────────────────
                if (colorIdx == 1)
                {
                    var untouched = VisionEngine.FindUntouchedBrightCells(analysis);
                    if (untouched.Count > 0 && untouched.Count <= 250)
                    {
                        foreach (Point pt in untouched)
                        {
                            if (!CheckSafetyAndKeys(gameHwnd))
                                return;
                            NativeMethods.SetCursorPos(pt.X, pt.Y);
                            NativeMethods.MouseLeftDown();
                            NativeMethods.WaitMicroseconds(edgeDwellMicros);
                            NativeMethods.MouseLeftUp();
                            NativeMethods.WaitMicroseconds(1500);
                        }
                    }
                }

                NativeMethods.WaitMicroseconds(18000);
                byte[]? slotAfter = VisionEngine.CapturePaletteSlot1Fingerprint(analysis.ClientScreenRect);

                // Se lo Slot 1 nella palette non è cambiato (manca ancora qualche pixel del colore corrente!),
                // esegue automaticamente una passata verticale ortogonale su tutti i segmenti ColSegments[c]
                if (!VisionEngine.HasPaletteSlot1Changed(slotBefore, slotAfter))
                {
                    ProgressChanged?.Invoke(colorIdx, numColors, $"🔍 Recupero pixel Colore {colorIdx} / {numColors}...");
                    if (!ExecuteVerticalSegmentsPass(analysis, gameHwnd, stepMicros, edgeDwellMicros, rowTurnMicros))
                        return;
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

    private bool ExecuteHorizontalSegmentsPass(
        CanvasAnalysisResult analysis,
        IntPtr gameHwnd,
        long stepMicros,
        long edgeDwellMicros,
        long rowTurnMicros)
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
                        Point pStart = analysis.GetCellScreenCenter(r, seg.Start);

                        NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        // Sosta sul bordo iniziale del segmento per garantire l'aggancio del frame su Unity
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int c = seg.Start; c <= seg.End; c++)
                        {
                            if (!_isRunning) return false;
                            Point pt = analysis.GetCellScreenCenter(r, c);
                            NativeMethods.SetCursorPos(pt.X, pt.Y);
                            NativeMethods.WaitMicroseconds(stepMicros);
                        }

                        // Sosta sul bordo finale del segmento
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
                        Point pStart = analysis.GetCellScreenCenter(r, seg.End);

                        NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int c = seg.End; c >= seg.Start; c--)
                        {
                            if (!_isRunning) return false;
                            Point pt = analysis.GetCellScreenCenter(r, c);
                            NativeMethods.SetCursorPos(pt.X, pt.Y);
                            NativeMethods.WaitMicroseconds(stepMicros);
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
        long stepMicros,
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
                        Point pStart = analysis.GetCellScreenCenter(seg.Start, c);

                        NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int r = seg.Start; r <= seg.End; r++)
                        {
                            if (!_isRunning) return false;
                            Point pt = analysis.GetCellScreenCenter(r, c);
                            NativeMethods.SetCursorPos(pt.X, pt.Y);
                            NativeMethods.WaitMicroseconds(stepMicros);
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
                        Point pStart = analysis.GetCellScreenCenter(seg.End, c);

                        NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                        if (!inDrag)
                        {
                            NativeMethods.MouseLeftDown();
                            inDrag = true;
                        }
                        NativeMethods.WaitMicroseconds(edgeDwellMicros);

                        for (int r = seg.End; r >= seg.Start; r--)
                        {
                            if (!_isRunning) return false;
                            Point pt = analysis.GetCellScreenCenter(r, c);
                            NativeMethods.SetCursorPos(pt.X, pt.Y);
                            NativeMethods.WaitMicroseconds(stepMicros);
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
        long stepMicros,
        long edgeDwellMicros)
    {
        // Rifinisce le prime e ultime 4 colonne attive e le prime e ultime 4 righe attive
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
                Point pStart = analysis.GetCellScreenCenter(seg.Start, c);
                NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                NativeMethods.MouseLeftDown();
                NativeMethods.WaitMicroseconds(edgeDwellMicros);

                for (int r = seg.Start; r <= seg.End; r++)
                {
                    if (!_isRunning) { NativeMethods.MouseLeftUp(); return false; }
                    Point pt = analysis.GetCellScreenCenter(r, c);
                    NativeMethods.SetCursorPos(pt.X, pt.Y);
                    NativeMethods.WaitMicroseconds(stepMicros);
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
                Point pStart = analysis.GetCellScreenCenter(r, seg.Start);
                NativeMethods.SetCursorPos(pStart.X, pStart.Y);
                NativeMethods.MouseLeftDown();
                NativeMethods.WaitMicroseconds(edgeDwellMicros);

                for (int c = seg.Start; c <= seg.End; c++)
                {
                    if (!_isRunning) { NativeMethods.MouseLeftUp(); return false; }
                    Point pt = analysis.GetCellScreenCenter(r, c);
                    NativeMethods.SetCursorPos(pt.X, pt.Y);
                    NativeMethods.WaitMicroseconds(stepMicros);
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
