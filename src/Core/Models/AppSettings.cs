using System;
using System.Windows.Forms;

namespace PixelBot.Core.Models;

internal static class AppMetadata
{
    public const string Version = "26.5.2";
    public const string Title   = "PixelBot v" + Version;
}

internal sealed class AppSettings
{
    public string EngineMode   { get; set; } = "In-Engine";
    public string Speed        { get; set; } = "1.0x";
    public string HK_Auto      { get; set; } = "F1";
    public string HK_Reset     { get; set; } = "F2";
    public string HK_Start     { get; set; } = @"\";
    public string HK_ToggleGui { get; set; } = "N";

    public static string NormalizeEngineMode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "In-Engine";

        string s = raw.Trim();
        if (s.Equals("Cursore", StringComparison.OrdinalIgnoreCase))
            return "Cursore";
        return "In-Engine";
    }

    public static string NormalizeSpeed(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "1.0x";

        string s = raw.Trim();
        if (s.StartsWith("0.50x")) return "0.50x";
        if (s.StartsWith("0.75x")) return "0.75x";
        if (s.StartsWith("1.0x"))  return "1.0x";
        if (s.StartsWith("1.25x")) return "1.25x";
        if (s.StartsWith("1.50x")) return "1.50x";
        if (s.StartsWith("2.0x"))  return "2.0x";
        if (s.StartsWith("3.0x"))  return "3.0x";
        if (s.StartsWith("Istant", StringComparison.OrdinalIgnoreCase)) return "Istantaneo";
        return "1.0x";
    }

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
