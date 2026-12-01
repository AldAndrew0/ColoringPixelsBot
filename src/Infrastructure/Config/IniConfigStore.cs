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
        var settings = new AppSettings
        {
            EngineMode = AppSettings.NormalizeEngineMode(ReadIni("Settings", "EngineMode", "In-Engine")),
            Speed      = AppSettings.NormalizeSpeed(ReadIni("Settings", "Speed", "1.0x"))
        };

        string hkLayoutVersion = ReadIni("Hotkeys", "LayoutVersion", "1");
        if (hkLayoutVersion != "3")
        {
            settings.HK_Auto      = "F1";
            settings.HK_Reset     = "F2";
            settings.HK_Start     = @"\";
            settings.HK_ToggleGui = "N";
            SaveAll(settings);
        }
        else
        {
            settings.HK_Auto      = ReadIni("Hotkeys", "AutoCalib", "F1");
            settings.HK_Reset     = ReadIni("Hotkeys", "Reset",     "F2");
            settings.HK_Start     = ReadIni("Hotkeys", "Start",     @"\");
            settings.HK_ToggleGui = ReadIni("Hotkeys", "ToggleGui", "N");
        }

        return settings;
    }

    public void SaveSpeed(AppSettings settings)
    {
        WriteIni("Settings", "EngineMode", AppSettings.NormalizeEngineMode(settings.EngineMode));
        WriteIni("Settings", "Speed",      AppSettings.NormalizeSpeed(settings.Speed));
    }

    public void SaveAll(AppSettings settings)
    {
        SaveSpeed(settings);
        WriteIni("Hotkeys", "LayoutVersion", "3");
        WriteIni("Hotkeys", "AutoCalib",     settings.HK_Auto.Trim().ToUpperInvariant());
        WriteIni("Hotkeys", "Reset",         settings.HK_Reset.Trim().ToUpperInvariant());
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
        catch
        {
            // Ignora errori di scrittura su percorsi read-only
        }
    }
}
