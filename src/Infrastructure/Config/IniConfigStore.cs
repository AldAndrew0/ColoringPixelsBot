using System;
using System.IO;
using System.Text;
using PixelBot.Core.Interfaces;
using PixelBot.Core.Models;
using PixelBot.Infrastructure.Platform;

namespace PixelBot.Infrastructure.Config;

internal sealed class IniConfigStore : IConfigStore
{
    private readonly string _iniPath;

    public IniConfigStore()
    {
        _iniPath = Path.Combine(AppContext.BaseDirectory, "PixelBot_Settings.ini");
    }

    public AppSettings Load()
    {
        var settings = new AppSettings();
        string hkLayoutVersion = ReadIni("Hotkeys", "LayoutVersion", "1");
        if (hkLayoutVersion != "3" && hkLayoutVersion != "4")
        {
            settings.HK_Start     = @"\";
            settings.HK_ToggleGui = "N";
            SaveAll(settings);
        }
        else
        {
            settings.HK_Start     = ReadIni("Hotkeys", "Start",     @"\");
            settings.HK_ToggleGui = ReadIni("Hotkeys", "ToggleGui", "N");
            if (hkLayoutVersion != "4")
                SaveAll(settings);
        }

        return settings;
    }

    public void SaveAll(AppSettings settings)
    {
        WriteIni("Hotkeys", "LayoutVersion", "4");
        WriteIni("Hotkeys", "Start",         settings.HK_Start.Trim().ToUpperInvariant());
        WriteIni("Hotkeys", "ToggleGui",     settings.HK_ToggleGui.Trim().ToUpperInvariant());
    }

    private string ReadIni(string section, string key, string defaultValue)
    {
        if (!File.Exists(_iniPath))
            return defaultValue;

        var sb = new StringBuilder(256);
        Win32Native.GetPrivateProfileString(section, key, defaultValue, sb, (uint)sb.Capacity, _iniPath);
        string val = sb.ToString().Trim();
        return string.IsNullOrEmpty(val) ? defaultValue : val;
    }

    private void WriteIni(string section, string key, string value)
    {
        try
        {
            Win32Native.WritePrivateProfileString(section, key, value, _iniPath);
        }
        catch { }
    }
}
