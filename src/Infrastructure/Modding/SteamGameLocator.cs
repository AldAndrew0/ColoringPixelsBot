using System;
using System.Diagnostics;
using System.IO;
using PixelBot.Core.Models;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Individua automaticamente le cartelle Managed su Steam per Coloring Pixels, Coloring Voxels e WooLoop.
/// </summary>
internal sealed class SteamGameLocator
{
    public bool IsGameRunning(GameTarget target = GameTarget.ColoringPixels)
    {
        return Process.GetProcessesByName(target.ProcessName()).Length > 0;
    }

    public GameTarget? DetectRunningGame()
    {
        if (IsGameRunning(GameTarget.WooLoop))
            return GameTarget.WooLoop;
        if (IsGameRunning(GameTarget.ColoringVoxels))
            return GameTarget.ColoringVoxels;
        if (IsGameRunning(GameTarget.ColoringPixels))
            return GameTarget.ColoringPixels;
        return null;
    }

    public string? FindManagedDirectory(GameTarget target = GameTarget.ColoringPixels)
    {
        string procName   = target.ProcessName();
        string folderName = target.SteamFolderName();
        string managedSub = target.ManagedSubPath();

        foreach (var proc in Process.GetProcessesByName(procName))
        {
            try
            {
                string? exePath = proc.MainModule?.FileName;
                if (!string.IsNullOrEmpty(exePath))
                {
                    string? gameDir = Path.GetDirectoryName(exePath);
                    if (!string.IsNullOrEmpty(gameDir))
                    {
                        string candidate = Path.Combine(gameDir, managedSub);
                        if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                            return candidate;
                    }
                }
            }
            catch { }
        }

        string[] steamRoots =
        {
            @"C:\Program Files (x86)\Steam",
            @"C:\Program Files\Steam",
            @"D:\SteamLibrary",
            @"E:\SteamLibrary",
            @"F:\SteamLibrary"
        };

        foreach (string root in steamRoots)
        {
            string candidate = Path.Combine(root, "steamapps", "common", folderName, managedSub);
            if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                return candidate;
        }

        const string vdfPath = @"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf";
        if (File.Exists(vdfPath))
        {
            try
            {
                foreach (string line in File.ReadAllLines(vdfPath))
                {
                    if (line.Contains("\"path\"", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = line.Split('"');
                        if (parts.Length >= 4)
                        {
                            string libPath = parts[3].Replace(@"\\", @"\");
                            string candidate = Path.Combine(libPath, "steamapps", "common", folderName, managedSub);
                            if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                                return candidate;
                        }
                    }
                }
            }
            catch { }
        }

        return null;
    }
}
