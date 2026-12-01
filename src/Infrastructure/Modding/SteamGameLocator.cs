using System;
using System.Diagnostics;
using System.IO;

namespace PixelBot.Infrastructure.Modding;

/// <summary>
/// Individua automaticamente la cartella Managed di Coloring Pixels su Steam e verifica se il gioco è attivo.
/// </summary>
internal sealed class SteamGameLocator
{
    public bool IsGameRunning()
    {
        return Process.GetProcessesByName("ColoringPixels").Length > 0;
    }

    public string? FindManagedDirectory()
    {
        foreach (var proc in Process.GetProcessesByName("ColoringPixels"))
        {
            try
            {
                string? exePath = proc.MainModule?.FileName;
                if (!string.IsNullOrEmpty(exePath))
                {
                    string? gameDir = Path.GetDirectoryName(exePath);
                    if (!string.IsNullOrEmpty(gameDir))
                    {
                        string candidate = Path.Combine(gameDir, "ColoringPixels_Data", "Managed");
                        if (File.Exists(Path.Combine(candidate, "Assembly-CSharp.dll")))
                            return candidate;
                    }
                }
            }
            catch { }
        }

        string[] commonPaths =
        {
            @"C:\Program Files (x86)\Steam\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"C:\Program Files\Steam\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"D:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"E:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed",
            @"F:\SteamLibrary\steamapps\common\Coloring Pixels\ColoringPixels_Data\Managed"
        };

        foreach (string p in commonPaths)
        {
            if (File.Exists(Path.Combine(p, "Assembly-CSharp.dll")))
                return p;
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
                            string candidate = Path.Combine(libPath, "steamapps", "common", "Coloring Pixels", "ColoringPixels_Data", "Managed");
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
