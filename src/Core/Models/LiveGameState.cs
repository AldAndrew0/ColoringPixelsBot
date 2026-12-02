using System;
using System.Collections.Generic;
using System.Drawing;

namespace PixelBot.Core.Models;

internal readonly record struct GridCellCoord(int X, int Y);

/// <summary>
/// Stato live esportato dal motore Unity (ClickTest 2D, Builder 3D oppure RopeManager WooLoop).
/// </summary>
internal sealed class LiveGameState
{
    public bool Is3DVoxel { get; init; }
    public bool IsWooLoop { get; init; }
    public int Cols { get; init; }
    public int Rows { get; init; }
    public int CurrentLayer { get; init; }
    public int TotalLayers { get; init; }
    public int RemainingVoxels { get; init; }
    public int ActiveColorVoxels { get; init; }
    public int TotalPins { get; init; }
    public int CurrentStep { get; init; }
    public int TotalSteps { get; init; }
    public bool IsGameOver { get; init; }
    public int TotalColors { get; init; }
    public int RemainingColors { get; init; }
    public int SelectedColorId { get; init; }
    public int UnityScreenW { get; init; }
    public int UnityScreenH { get; init; }
    public double Cell0UnityX { get; init; }
    public double Cell0UnityY { get; init; }
    public double CellEndUnityX { get; init; }
    public double CellEndUnityY { get; init; }
    public List<GridCellCoord> TargetCells { get; init; } = new();

    public double GetPixelSquareWidth(Rectangle clientRect)
    {
        if (Cols <= 1 || UnityScreenW <= 0) return 0;
        double dxUnity = Math.Abs(CellEndUnityX - Cell0UnityX) / (Cols - 1);
        return dxUnity * ((double)clientRect.Width / UnityScreenW);
    }

    public double GetPixelSquareHeight(Rectangle clientRect)
    {
        if (Rows <= 1 || UnityScreenH <= 0) return 0;
        double dyUnity = Math.Abs(CellEndUnityY - Cell0UnityY) / (Rows - 1);
        return dyUnity * ((double)clientRect.Height / UnityScreenH);
    }

    /// <summary>
    /// Calcola le coordinate schermo Windows esatte del centro della cella quadrata (gridX, gridY),
    /// invertendo ClickTest::CastRay indipendentemente da DPI, zoom, pan o forma del disegno.
    /// </summary>
    public Point GetExactScreenPoint(int gridX, int gridY, Rectangle clientRect, double subOffsetX = 0.0, double subOffsetY = 0.0)
    {
        double stepUx = (Cols > 1) ? (CellEndUnityX - Cell0UnityX) / (Cols - 1) : 0.0;
        double stepUy = (Rows > 1) ? (CellEndUnityY - Cell0UnityY) / (Rows - 1) : 0.0;

        double ux = Cell0UnityX + (gridX + subOffsetX) * stepUx;
        double uy = Cell0UnityY + (gridY + subOffsetY) * stepUy;

        double scaleX = (double)clientRect.Width  / Math.Max(1, UnityScreenW);
        double scaleY = (double)clientRect.Height / Math.Max(1, UnityScreenH);

        int winX = clientRect.Left + (int)Math.Round(ux * scaleX);
        int winY = clientRect.Top  + (int)Math.Round((UnityScreenH - uy) * scaleY);
        return new Point(winX, winY);
    }
}
