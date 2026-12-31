using SambarreyDart.Presentation.Device;

namespace SambarreyDart.App.Services;

/// <summary>Dimensions de l'écran, en points (iOS) ou dp (Android).</summary>
internal sealed class ScreenInfo : IDeviceInfoProvider
{
    public ScreenInfo()
    {
        Read(DeviceDisplay.Current.MainDisplayInfo);
        DeviceDisplay.Current.MainDisplayInfoChanged += (_, e) =>
        {
            Read(e.DisplayInfo);
            ScreenWidthChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    public double SmallestScreenWidth { get; private set; }

    public double ScreenWidth { get; private set; }

    public event EventHandler? ScreenWidthChanged;

    private void Read(DisplayInfo info)
    {
        var density = info.Density > 0 ? info.Density : 1;
        ScreenWidth = info.Width / density;
        SmallestScreenWidth = Math.Min(info.Width, info.Height) / density;
    }
}
