using PixelBot.Core.Models;

namespace PixelBot.Core.Interfaces;

internal interface IConfigStore
{
    AppSettings Load();
    void SaveAll(AppSettings settings);
}
