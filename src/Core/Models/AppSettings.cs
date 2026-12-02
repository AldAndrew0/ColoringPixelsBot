using System;
using System.Windows.Forms;

namespace PixelBot.Core.Models;

internal static class AppMetadata
{
    public const string Version = "26.5.4";
    public const string Title   = "PixelBot v" + Version;
}

internal sealed class AppSettings
{
    public string HK_Auto      { get; set; } = "F1";
    public string HK_Reset     { get; set; } = "F2";
    public string HK_Start     { get; set; } = @"\";
    public string HK_ToggleGui { get; set; } = "N";

    public static string FormatKeyForDisplay(Keys key)
    {
        if (key == Keys.Oem5 || key == Keys.OemBackslash)
            return @"\";
        return key.ToString().ToUpperInvariant();
    }

    public static Keys ParseKey(string raw, Keys fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        string s = raw.Trim().ToUpperInvariant();
        if (s == @"\" || s == "|" || s == "OEM5" || s == "OEMBACKSLASH" || s == "OEM102")
            return Keys.Oem5;

        if (s.Length == 1 && s[0] >= 'A' && s[0] <= 'Z')
            return (Keys)s[0];
        if (s.Length == 1 && s[0] >= '0' && s[0] <= '9')
            return (Keys)s[0];

        if (Enum.TryParse<Keys>(s, true, out Keys parsed) && parsed != Keys.None)
            return parsed;

        return fallback;
    }
}
