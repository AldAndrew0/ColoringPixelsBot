using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;

namespace PixelBot.Application.Bot;

/// <summary>
/// Motore di colorazione mirata (Sniper Mode):
/// colora solo le celle non ancora colorate del numero attualmente selezionato,
/// raggruppandole in micro-segmenti orizzontali contigui e cliccando al centro esatto di ogni pixel quadrato.
/// </summary>
internal sealed class TargetedBotEngine : IBotEngine
{
    private readonly IInputService _input;
    private readonly IGameModService _modService;

    private volatile bool _isRunning;
    private Thread? _workerThread;

    public bool IsRunning => _isRunning;

    public event Action<int, int, string>? ProgressChanged;
    public event Action<string, bool>? Finished;

    public TargetedBotEngine(IInputService input, IGameModService modService)
    {
        _input = input;
        _modService = modService;
    }

    public void Stop()
    {
        _modService.StopInEngine();
        if (!_isRunning)
            return;

        _isRunning = false;
        _input.MouseLeftUp();
    }

    public void StartTargeted(IntPtr gameHwnd, string speedPreset)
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

    public void StartInEngine(string speedPreset, bool activeColorOnly)
    {
        if (_isRunning)
        {
            Stop();
            return;
        }

        int pixelsPerFrame = GetInEnginePixelsPerFrame(speedPreset);
        if (!_modService.StartInEngine(pixelsPerFrame, activeColorOnly, out string err))
        {
            Finished?.Invoke(err, false);
            return;
        }

        _isRunning = true;
        _workerThread = new Thread(() => RunInEngineMonitorLoop(activeColorOnly))
        {
            IsBackground = true
        };
        _workerThread.Start();
    }

    private static int GetInEnginePixelsPerFrame(string speedPreset) => AppSettings.NormalizeSpeed(speedPreset) switch
    {
        "0.50x"      => 2,
        "0.75x"      => 5,
        "1.0x"       => 12,
        "1.25x"      => 25,
        "1.50x"      => 50,
        "2.0x"       => 100,
        "3.0x"       => 250,
        "Istantaneo" => 999999,
        _            => 12
    };

    private void RunInEngineMonitorLoop(bool activeColorOnly)
    {
        try
        {
            // Attesa breve iniziale perché Unity processi pb_engine.cmd
            Thread.Sleep(160);

            while (_isRunning)
            {
                if (_modService.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 200) && state != null)
                {
                    if (state.RemainingColors <= 0)
                    {
                        _modService.StopInEngine();
                        _isRunning = false;
                        Finished?.Invoke("Completato al 100%", true);
                        return;
                    }

                    int completedColors = Math.Max(0, state.TotalColors - state.RemainingColors);
                    int currentIdx = Math.Min(state.TotalColors, completedColors + 1);
                    string label = activeColorOnly
                        ? $"Colore #{state.SelectedColorId} ({state.TargetCells.Count} px)"
                        : $"In-Engine #{state.SelectedColorId} ({state.TargetCells.Count} px) • {currentIdx}/{state.TotalColors}";
                    ProgressChanged?.Invoke(currentIdx, state.TotalColors, label);
                }

                if (!_modService.IsInEngineCommandActive())
                {
                    _isRunning = false;
                    string doneMsg = activeColorOnly ? "Colore completato" : "Completato al 100%";
                    Finished?.Invoke(doneMsg, true);
                    return;
                }

                Thread.Sleep(130);
            }
        }
        finally
        {
            if (!_isRunning)
                _modService.StopInEngine();
            _isRunning = false;
        }
    }

    private static void GetTargetedTimings(
        string speedPreset,
        out long dragStepMicros,
        out long edgeDwellMicros,
        out long singleClickMicros,
        out long jumpGapMicros)
    {
        switch (AppSettings.NormalizeSpeed(speedPreset))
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
            default:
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

        if (_input.IsKeyDown(Keys.Escape))
        {
            _isRunning = false;
            _input.MouseLeftUp();
            Finished?.Invoke("Stop di emergenza (ESC)", false);
            return false;
        }

        if (gameHwnd != IntPtr.Zero)
        {
            IntPtr fg = _input.GetForegroundWindow();
            if (fg != gameHwnd && !_input.IsColoringPixelsWindow(fg, gameHwnd))
            {
                _isRunning = false;
                _input.MouseLeftUp();
                Finished?.Invoke("Pausa: finestra di gioco non attiva", false);
                return false;
            }
        }

        return true;
    }

    private readonly record struct RowRun(int Y, int XStart, int XEnd);

    private static List<RowRun> BuildContiguousRuns(LiveGameState state, Rectangle clientRect, out int skippedOffscreen)
    {
        skippedOffscreen = 0;
        var runs = new List<RowRun>();
        if (state.TargetCells.Count == 0)
            return runs;

        int minWinX = clientRect.Left + 4;
        int maxWinX = clientRect.Right - 4;
        int minWinY = clientRect.Top + 4;
        int maxWinY = clientRect.Bottom - Math.Max(135, (int)Math.Round(clientRect.Height * 0.145));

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
                // Assicura che Coloring Pixels abbia realmente ricevuto il focus prima del primo check
                for (int i = 0; i < 12 && _isRunning; i++)
                {
                    IntPtr fg = _input.GetForegroundWindow();
                    if (fg == gameHwnd || _input.IsColoringPixelsWindow(fg, gameHwnd))
                        break;

                    _input.ActivateWindow(gameHwnd);
                    Thread.Sleep(40);
                }
                Thread.Sleep(50);
            }

            int lastColorId = -1;
            int sameColorRetries = 0;

            while (_isRunning)
            {
                if (!CheckSafetyAndKeys(gameHwnd))
                    return;

                if (!_input.TryGetClientScreenRect(gameHwnd, out Rectangle clientRect))
                {
                    Finished?.Invoke("Finestra Coloring Pixels minimizzata", false);
                    return;
                }

                if (!_modService.RequestAndReadLiveState(out LiveGameState? state, timeoutMs: 260) || state == null)
                {
                    // Un singolo retry breve se Unity era impegnato in un autosave
                    Thread.Sleep(60);
                    if (!_modService.RequestAndReadLiveState(out state, timeoutMs: 260) || state == null)
                    {
                        Finished?.Invoke("Nessun livello aperto nel gioco", false);
                        return;
                    }
                }

                if (state.RemainingColors <= 0)
                {
                    _isRunning = false;
                    Finished?.Invoke("Completato al 100%", true);
                    return;
                }

                if (state.SelectedColorId <= 0)
                {
                    Finished?.Invoke("Seleziona un colore nella tavolozza", false);
                    return;
                }

                int completedColors = Math.Max(0, state.TotalColors - state.RemainingColors);
                int currentIdx = Math.Min(state.TotalColors, completedColors + 1);

                if (state.SelectedColorId == lastColorId)
                {
                    sameColorRetries++;
                    if (sameColorRetries > 5)
                    {
                        Finished?.Invoke("Pixel fuori schermo (fai zoom out)", false);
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
                        Finished?.Invoke("Pixel fuori schermo (fai zoom out)", false);
                        return;
                    }

                    Thread.Sleep(55);
                    continue;
                }

                long curDragStep = dragStepMicros    + (sameColorRetries * 450);
                long curEdge     = edgeDwellMicros   + (sameColorRetries * 2000);
                long curClick    = singleClickMicros + (sameColorRetries * 2200);

                string label = sameColorRetries == 0
                    ? $"Colore #{state.SelectedColorId} ({state.TargetCells.Count} px) • {currentIdx}/{state.TotalColors}"
                    : $"Rifinitura #{state.SelectedColorId} ({state.TargetCells.Count} px)";
                ProgressChanged?.Invoke(currentIdx, state.TotalColors, label);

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

                    if (curY != prevY)
                    {
                        rowDir = (prevY == int.MinValue) ? 1 : -rowDir;
                        prevY = curY;
                    }

                    if (rowDir > 0)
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

                _input.WaitMicroseconds(25000);
            }
        }
        finally
        {
            _input.MouseLeftUp();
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
            Point pt = state.GetExactScreenPoint(run.XStart, run.Y, clientRect);
            _input.MoveCursorHardware(pt.X, pt.Y);
            _input.WaitMicroseconds(450);
            _input.MouseLeftDown();
            _input.WaitMicroseconds(singleClickMicros);
            _input.MouseLeftUp();
            _input.WaitMicroseconds(jumpGapMicros);
            return true;
        }

        int startX = leftToRight ? run.XStart : run.XEnd;
        int endX   = leftToRight ? run.XEnd   : run.XStart;
        int step   = leftToRight ? 1 : -1;

        Point pStart = state.GetExactScreenPoint(startX, run.Y, clientRect);
        _input.MoveCursorHardware(pStart.X, pStart.Y);
        _input.WaitMicroseconds(400);
        _input.MouseLeftDown();
        _input.WaitMicroseconds(edgeDwellMicros);

        try
        {
            for (int gx = startX; ; gx += step)
            {
                if (!_isRunning)
                    return false;

                Point pt = state.GetExactScreenPoint(gx, run.Y, clientRect);
                _input.MoveCursorHardware(pt.X, pt.Y);
                _input.WaitMicroseconds(dragStepMicros);

                if (gx == endX)
                    break;
            }

            _input.WaitMicroseconds(edgeDwellMicros);
        }
        finally
        {
            _input.MouseLeftUp();
        }

        _input.WaitMicroseconds(jumpGapMicros);
        return true;
    }
}
