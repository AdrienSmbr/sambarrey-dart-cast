using SambarreyDart.Presentation.Device;

namespace SambarreyDart.Ui.Services;

/// <summary>Rôle de l'appareil, décidé une fois au démarrage (voir <see cref="DeviceProfile"/>).</summary>
public sealed class DeviceContext(IDeviceInfoProvider device)
{
    public DeviceProfile Profile { get; } = DeviceProfiles.Of(device);

    public bool IsPhone => Profile.IsPhone();

    public bool IsTablet => Profile.IsTablet();
}
