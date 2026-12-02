using System;
using System.Windows.Forms;
using PixelBot.Application.Bot;
using PixelBot.Application.Presenters;
using PixelBot.Infrastructure.Audio;
using PixelBot.Infrastructure.Config;
using PixelBot.Infrastructure.Modding;
using PixelBot.Infrastructure.Platform;
using PixelBot.Presentation.Views;

namespace PixelBot;

/// <summary>
/// Composition Root: assembla i layer Core, Infrastructure, Application e Presentation secondo Clean Architecture + MVP.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var singleInstance = new SingleInstanceService();
        if (!singleInstance.TryAcquireOrSignalExisting())
            return;

        Win32Native.timeBeginPeriod(1);
        try
        {
            System.Windows.Forms.Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

            // Infrastructure
            var configStore   = new IniConfigStore();
            var soundService  = new SoftSoundService();
            var inputService  = new Win32InputService();
            var gameLocator   = new SteamGameLocator();
            var ipcBridge     = new GameStateIpcBridge();
            var pixelsPatcher = new AssemblyIlPatcher(gameLocator);
            var voxelsPatcher = new VoxelsIlPatcher(gameLocator);
            var woolPatcher   = new WooLoopIlPatcher(gameLocator);
            var modService    = new GameModService(gameLocator, ipcBridge, pixelsPatcher, voxelsPatcher, woolPatcher);

            // Application
            var botEngine = new TargetedBotEngine(modService);

            // Presentation (MVP View + Presenter)
            using var mainForm = new MainForm();
            using var presenter = new ModMenuPresenter(
                view: mainForm,
                bot: botEngine,
                modService: modService,
                configStore: configStore,
                input: inputService,
                sound: soundService,
                singleInstance: singleInstance);

            System.Windows.Forms.Application.Run(mainForm);
        }
        finally
        {
            Win32Native.timeEndPeriod(1);
        }
    }
}
