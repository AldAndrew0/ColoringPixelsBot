namespace PixelBot.Core.Models;

/// <summary>
/// Gioco supportato dal Mod Menu multi-gioco (2D Coloring Pixels / 3D Coloring Voxels).
/// </summary>
internal enum GameTarget
{
    ColoringPixels = 0,
    ColoringVoxels = 1
}

internal static class GameTargetExtensions
{
    public static string DisplayName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "Coloring Voxels",
        _ => "Coloring Pixels"
    };

    public static string ShortBadge(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "3D VOXELS",
        _ => "2D PIXELS"
    };

    public static string ProcessName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "ColoringVoxels",
        _ => "ColoringPixels"
    };

    public static string SteamFolderName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "Coloring Voxels",
        _ => "Coloring Pixels"
    };

    public static string ManagedSubPath(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => @"ColoringVoxels_Data\Managed",
        _ => @"ColoringPixels_Data\Managed"
    };
}
