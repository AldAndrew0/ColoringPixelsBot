using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PixelBot;

internal sealed class AppConfig
{
    public const string AppVersion = "26.6.0";
    public const string AppTitle   = "PixelBot v" + AppVersion;

    public string IniPath { get; }

    public string Grid        { get; set; } = "32x32";
    public string Colors      { get; set; } = "10";
    public string Speed       { get; set; } = "1.0x (Originale)";
    public string ColorSwitch { get; set; } = "Auto (Gioco)";

    public string HK_Auto  { get; set; } = "F5";
    public string HK_Reset { get; set; } = "F3";
    public string HK_Start { get; set; } = "Z";

    public AppConfig()
    {
        IniPath = Path.Combine(AppContext.BaseDirectory, "PixelBot_Settings.ini");
        Load();
    }

    public void Load()
    {
        Grid        = ReadIni("Settings", "Grid",        "32x32");
        Colors      = ReadIni("Settings", "Colors",      "10");
        Speed       = ReadIni("Settings", "Speed",       "1.0x (Originale)");
        ColorSwitch = ReadIni("Settings", "ColorSwitch", "Auto (Gioco)");

        if (int.TryParse(Speed, out _))
            Speed = "1.0x (Originale)";

        HK_Auto  = ReadIni("Hotkeys", "AutoCalib", "F5");
        HK_Reset = ReadIni("Hotkeys", "Reset",     "F3");
        HK_Start = ReadIni("Hotkeys", "Start",     "Z");
    }

    public void SaveSettingsOnly()
    {
        WriteIni("Settings", "Grid",        Grid.Trim());
        WriteIni("Settings", "Colors",      Colors.Trim());
        WriteIni("Settings", "Speed",       Speed);
        WriteIni("Settings", "ColorSwitch", ColorSwitch);
    }

    public void SaveAll()
    {
        SaveSettingsOnly();
        WriteIni("Hotkeys", "AutoCalib", HK_Auto.Trim());
        WriteIni("Hotkeys", "Reset",     HK_Reset.Trim());
        WriteIni("Hotkeys", "Start",     HK_Start.Trim());
    }

    private string ReadIni(string section, string key, string defaultValue)
    {
        if (!File.Exists(IniPath))
            return defaultValue;

        var sb = new StringBuilder(256);
        NativeMethods.GetPrivateProfileString(section, key, defaultValue, sb, (uint)sb.Capacity, IniPath);
        string val = sb.ToString().Trim();
        return string.IsNullOrEmpty(val) ? defaultValue : val;
    }

    private void WriteIni(string section, string key, string value)
    {
        try
        {
            NativeMethods.WritePrivateProfileString(section, key, value, IniPath);
        }
        catch
        {
            // Ignora errori di scrittura su dischi read-only
        }
    }

    public static bool TryParseGrid(string raw, out int cols, out int rows)
    {
        cols = 0;
        rows = 0;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var m = Regex.Match(raw.Trim(), @"^(\d+)\s*[xX×]\s*(\d+)$");
        if (!m.Success)
            return false;

        if (!int.TryParse(m.Groups[1].Value, out cols) || !int.TryParse(m.Groups[2].Value, out rows))
            return false;

        return cols >= 2 && rows >= 2 && cols <= 1000 && rows <= 1000;
    }

    public static Keys ParseKey(string raw, Keys fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        string s = raw.Trim().ToUpperInvariant();
        if (s.Length == 1 && s[0] >= 'A' && s[0] <= 'Z')
            return (Keys)s[0];
        if (s.Length == 1 && s[0] >= '0' && s[0] <= '9')
            return (Keys)s[0];

        if (Enum.TryParse<Keys>(s, true, out Keys parsed) && parsed != Keys.None)
            return parsed;

        return fallback;
    }
}
