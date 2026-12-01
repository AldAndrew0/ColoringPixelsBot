using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

internal interface IConfigStore
{
    AppSettings Load();
    void SaveSpeed(AppSettings settings);
    void SaveAll(AppSettings settings);
}
