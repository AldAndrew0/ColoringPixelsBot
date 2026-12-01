using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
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

    /// <summary>
    /// Avvia la colorazione mirata (Sniper Mode): legge direttamente dalla camera e dalla griglia di Unity
    /// SOLO le celle del colore attualmente selezionato (le stesse evidenziate dall'Evidenziatore),
    /// cliccando esattamente al centro di ogni pixel quadrato senza fare nessuna onda a vuoto.
    /// </summary>
    public void StartTargeted(
        IntPtr gameHwnd,
        string speedPreset)
    {
        if (_isRunning)
        {
            Stop();
            return;
        }

        _isRunning = true;
        _workerThread = new Thread(() => RunTargetedLoop(gameHwnd, speedPreset))
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest
        };
        _workerThread.Start();
    }

    private static void GetTargetedTimings(
        string speedPreset,
        out long dragStepMicros,
        out long edgeDwellMicros,
        out long singleClickMicros,
        out long jumpGapMicros)
    {
        switch (AppConfig.NormalizeSpeed(speedPreset))
        {
            case "0.50x":
                dragStepMicros    = 2200;
                edgeDwellMicros   = 8500;
                singleClickMicros = 9000;
                jumpGapMicros     = 3500;
                break;
            case "0.75x":
                dragStepMicros    = 1500;
                edgeDwellMicros   = 6500;
                singleClickMicros = 7000;
                jumpGapMicros     = 2500;
                break;
            case "1.25x":
                dragStepMicros    = 750;
                edgeDwellMicros   = 4200;
                singleClickMicros = 4800;
                jumpGapMicros     = 1400;
                break;
            case "1.50x":
                dragStepMicros    = 550;
                edgeDwellMicros   = 3600;
                singleClickMicros = 4200;
                jumpGapMicros     = 1100;
                break;
            case "2.0x":
                dragStepMicros    = 400;
                edgeDwellMicros   = 3000;
                singleClickMicros = 3600;
                jumpGapMicros     = 900;
                break;
            case "3.0x":
                dragStepMicros    = 260;
                edgeDwellMicros   = 2400;
                singleClickMicros = 3000;
                jumpGapMicros     = 650;
                break;
            default: // "1.0x"
                dragStepMicros    = 1050;
                edgeDwellMicros   = 5200;
                singleClickMicros = 5800;
                jumpGapMicros     = 1800;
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

    private readonly record struct RowRun(int Y, int XStart, int XEnd);

    private static List<RowRun> BuildContiguousRuns(
        LiveGameState state,
        Rectangle clientRect,
        out int skippedOffscreen)
    {
        skippedOffscreen = 0;
        var runs = new List<RowRun>();
        if (state.TargetCells.Count == 0)
            return runs;

        // Area cliccabile sicura: esclude la barra della palette in basso (~14.5% dell'altezza client)
        int minWinX = clientRect.Left + 4;
        int maxWinX = clientRect.Right - 4;
        int minWinY = clientRect.Top + 4;
        int maxWinY = clientRect.Bottom - Math.Max(135, (int)Math.Round(clientRect.Height * 0.145));

        // Raggruppa per riga Y (già ordinati dall'alto in basso e da sinistra a destra)
        var byRow = new SortedDictionary<int, List<int>>(Comparer<int>.Create((a, b) => b.CompareTo(a)));
        foreach (var cell in state.TargetCells)
        {
            Point pt = state.GetExactScreenPoint(cell.X, cell.Y, clientRect);
            if (pt.X < minWinX || pt.X > maxWinX || pt.Y < minWinY || pt.Y > maxWinY)
            {
                skippedOffscreen++;
                continue;
            }

            if (!byRow.TryGetValue(cell.Y, out var xs))
            {
                xs = new List<int>();
                byRow[cell.Y] = xs;
            }
            xs.Add(cell.X);
        }

        foreach (var kv in byRow)
        {
            int y = kv.Key;
            List<int> xs = kv.Value;
            xs.Sort();

            int start = xs[0];
            int prev  = xs[0];
            for (int i = 1; i < xs.Count; i++)
            {
                int cur = xs[i];
                if (cur == prev + 1)
                {
                    prev = cur;
                }
                else if (cur > prev + 1)
                {
                    runs.Add(new RowRun(y, start, prev));
                    start = cur;
                    prev  = cur;
                }
            }
            runs.Add(new RowRun(y, start, prev));
        }

        return runs;
    }

    private void RunTargetedLoop(IntPtr gameHwnd, string speedPreset)
    {
        GetTargetedTimings(speedPreset, out long dragStepMicros, out long edgeDwellMicros, out long singleClickMicros, out long jumpGapMicros);

        try
        {
            if (gameHwnd != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(gameHwnd);
                Thread.Sleep(60);
            }

            int lastColorId = -1;
            int sameColorRetries = 0;

            while (_isRunning)
            {
                if (!CheckSafetyAndKeys(gameHwnd))
                    return;

                if (!NativeMethods.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
                {
                    Finished?.Invoke("⚠️ Finestra Coloring Pixels minimizzata", false);
                    return;
                }

                // Richiede a Unity lo snapshot live esatto (camera + celle non colorate del colore selezionato)
                if (!GameModPatcher.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 220) || state == null)
                {
                    Finished?.Invoke("⚠️ Nessun livello aperto rilevato dal gioco", false);
                    return;
                }

                if (state.RemainingColors <= 0)
                {
                    _isRunning = false;
                    Finished?.Invoke("✅ Disegno completato al 100%!", true);
                    return;
                }

                if (state.SelectedColorId <= 0)
                {
                    Finished?.Invoke("⚠️ Seleziona un colore nella tavolozza e riavvia", false);
                    return;
                }

                int completedColors = Math.Max(0, state.TotalColors - state.RemainingColors);
                int currentIdx = Math.Min(state.TotalColors, completedColors + 1);

                if (state.SelectedColorId == lastColorId)
                {
                    sameColorRetries++;
                    if (sameColorRetries > 5)
                    {
                        Finished?.Invoke("⚠️ Alcuni pixel sono fuori schermo (fai zoom out)", false);
                        return;
                    }
                }
                else
                {
                    lastColorId = state.SelectedColorId;
                    sameColorRetries = 0;
                }

                var runs = BuildContiguousRuns(state, clientRect, out int skippedOffscreen);
                if (runs.Count == 0)
                {
                    if (skippedOffscreen > 0)
                    {
                        Finished?.Invoke("⚠️ Pixel del colore corrente fuori schermo (zoom out)", false);
                        return;
                    }

                    // Tutte le celle di questo colore sono già completate: attendi auto-switch del gioco
                    Thread.Sleep(55);
                    continue;
                }

                // Su eventuali retry per singoli pixel saltati, rallenta leggermente per garanzia al 100%
                long curDragStep = dragStepMicros    + (sameColorRetries * 450);
                long curEdge     = edgeDwellMicros   + (sameColorRetries * 2000);
                long curClick    = singleClickMicros + (sameColorRetries * 2200);

                string label = sameColorRetries == 0
                    ? $"🎯 Colore #{state.SelectedColorId} ({state.TargetCells.Count} px) • {currentIdx}/{state.TotalColors}"
                    : $"🔍 Rifinitura #{state.SelectedColorId} ({state.TargetCells.Count} px rimasti)";
                ProgressChanged?.Invoke(currentIdx, state.TotalColors, label);

                // Percorre SOLO le righe che contengono celle del colore selezionato (alternando L->R / R->L per riga)
                int prevY = int.MinValue;
                int rowDir = 1;
                int runIdx = 0;

                while (runIdx < runs.Count)
                {
                    if (!CheckSafetyAndKeys(gameHwnd))
                        return;

                    int curY = runs[runIdx].Y;
                    int rowEndIdx = runIdx;
                    while (rowEndIdx + 1 < runs.Count && runs[rowEndIdx + 1].Y == curY)
                        rowEndIdx++;

                    if (prevY != int.MinValue)
                        rowDir = -rowDir;
                    prevY = curY;

                    if (rowDir == 1)
                    {
                        for (int k = runIdx; k <= rowEndIdx; k++)
                        {
                            if (!ExecuteTargetRun(state, clientRect, runs[k], leftToRight: true, gameHwnd, curDragStep, curEdge, curClick, jumpGapMicros))
                                return;
                        }
                    }
                    else
                    {
                        for (int k = rowEndIdx; k >= runIdx; k--)
                        {
                            if (!ExecuteTargetRun(state, clientRect, runs[k], leftToRight: false, gameHwnd, curDragStep, curEdge, curClick, jumpGapMicros))
                                return;
                        }
                    }

                    runIdx = rowEndIdx + 1;
                }

                // Breve pausa di 25ms per permettere a Unity di processare l'ultimo click e scalare la palette
                NativeMethods.WaitMicroseconds(25000);
            }
        }
        finally
        {
            NativeMethods.MouseLeftUp();
            _isRunning = false;
        }
    }

    private bool ExecuteTargetRun(
        LiveGameState state,
        Rectangle clientRect,
        RowRun run,
        bool leftToRight,
        IntPtr gameHwnd,
        long dragStepMicros,
        long edgeDwellMicros,
        long singleClickMicros,
        long jumpGapMicros)
    {
        if (!CheckSafetyAndKeys(gameHwnd))
            return false;

        if (run.XStart == run.XEnd)
        {
            // Singolo pixel quadrato isolato: clicca esattamente al centro morto del quadrato
            Point pt = state.GetExactScreenPoint(run.XStart, run.Y, clientRect);
            NativeMethods.MoveCursorHardware(pt.X, pt.Y);
            NativeMethods.WaitMicroseconds(450);
            NativeMethods.MouseLeftDown();
            NativeMethods.WaitMicroseconds(singleClickMicros);
            NativeMethods.MouseLeftUp();
            NativeMethods.WaitMicroseconds(jumpGapMicros);
            return true;
        }

        // Segmento contiguo di pixel dello STESSO colore selezionato:
        // trascina esattamente lungo il centro dei pixel quadrati da start a end e poi solleva il mouse
        int startX = leftToRight ? run.XStart : run.XEnd;
        int endX   = leftToRight ? run.XEnd   : run.XStart;
        int step   = leftToRight ? 1 : -1;

        Point pStart = state.GetExactScreenPoint(startX, run.Y, clientRect);
        NativeMethods.MoveCursorHardware(pStart.X, pStart.Y);
        NativeMethods.WaitMicroseconds(400);
        NativeMethods.MouseLeftDown();
        NativeMethods.WaitMicroseconds(edgeDwellMicros);

        try
        {
            for (int gx = startX; ; gx += step)
            {
                if (!_isRunning)
                    return false;

                Point pt = state.GetExactScreenPoint(gx, run.Y, clientRect);
                NativeMethods.MoveCursorHardware(pt.X, pt.Y);
                NativeMethods.WaitMicroseconds(dragStepMicros);

                if (gx == endX)
                    break;
            }

            NativeMethods.WaitMicroseconds(edgeDwellMicros);
        }
        finally
        {
            NativeMethods.MouseLeftUp();
        }

        NativeMethods.WaitMicroseconds(jumpGapMicros);
        return true;
    }
}
