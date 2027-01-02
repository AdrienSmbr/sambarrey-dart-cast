namespace SambarreyDart.Presentation.Device;

/// <summary>Dimensions de l'écran, fournies par l'app, en dp (Android) ou en points (iOS).</summary>
public interface IDeviceInfoProvider
{
    /// <summary>Plus petit côté de l'écran : ne change pas quand on tourne l'appareil.</summary>
    double SmallestScreenWidth { get; }
}
