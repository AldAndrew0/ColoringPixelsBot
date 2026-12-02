namespace PixelBot.Core.Models;

/// <summary>
/// Giochi supportati dal Mod Menu multi-gioco (Coloring Pixels, Coloring Voxels, WooLoop).
/// </summary>
internal enum GameTarget
{
    ColoringPixels = 0,
    ColoringVoxels = 1,
    WooLoop        = 2
}

internal static class GameTargetExtensions
{
    public static string DisplayName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "Coloring Voxels",
        GameTarget.WooLoop        => "WooLoop",
        _                         => "Coloring Pixels"
    };

    public static string ShortBadge(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "VOXELS",
        GameTarget.WooLoop        => "WOOLOOP",
        _                         => "PIXELS"
    };

    public static string ProcessName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "ColoringVoxels",
        GameTarget.WooLoop        => "WooLoop",
        _                         => "ColoringPixels"
    };

    public static string SteamFolderName(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => "Coloring Voxels",
        GameTarget.WooLoop        => "WooLoop",
        _                         => "Coloring Pixels"
    };

    public static string ManagedSubPath(this GameTarget target) => target switch
    {
        GameTarget.ColoringVoxels => @"ColoringVoxels_Data\Managed",
        GameTarget.WooLoop        => @"WooLoop_Data\Managed",
        _                         => @"ColoringPixels_Data\Managed"
    };
}
