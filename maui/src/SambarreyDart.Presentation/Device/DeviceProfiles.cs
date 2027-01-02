namespace SambarreyDart.Presentation.Device;

/// <summary>Règle qui déduit le rôle de l'appareil de la taille de son écran, en dp (Android) ou en points (iOS).</summary>
public static class DeviceProfiles
{
    /// <summary>Seuil habituel entre téléphone et tablette : 600 sur le plus petit côté.</summary>
    public const int TabletMinWidth = 600;

    /// <summary>
    /// Le plus petit côté ne dépend pas de la rotation : un téléphone reste un
    /// téléphone en paysage, là où la largeur seule le ferait passer pour une
    /// tablette dès qu'on le tourne.
    /// </summary>
    public static DeviceProfile Of(double smallestScreenWidth) =>
        smallestScreenWidth >= TabletMinWidth ? DeviceProfile.Tablet : DeviceProfile.Phone;

    /// <summary>Rôle de l'appareil décrit par <paramref name="device"/>.</summary>
    public static DeviceProfile Of(IDeviceInfoProvider device) => Of(device.SmallestScreenWidth);
}
