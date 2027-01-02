using SambarreyDart.Presentation.Device;

namespace SambarreyDart.App.Services;

/// <summary>Dimensions de l'écran, en points (iOS) ou dp (Android), lues une fois au démarrage.</summary>
internal sealed class ScreenInfo : IDeviceInfoProvider
{
    public ScreenInfo()
    {
        var info = DeviceDisplay.Current.MainDisplayInfo;
        SmallestScreenWidth = Math.Min(info.Width, info.Height) / (info.Density > 0 ? info.Density : 1);
    }

    public double SmallestScreenWidth { get; }
}
