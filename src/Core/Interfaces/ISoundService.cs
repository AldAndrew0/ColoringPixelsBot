namespace PixelBot.Core.Interfaces;

internal interface ISoundService
{
    void PlayClick();
    void PlayReady();
    void PlayComplete();
    void PlayStop();
}
