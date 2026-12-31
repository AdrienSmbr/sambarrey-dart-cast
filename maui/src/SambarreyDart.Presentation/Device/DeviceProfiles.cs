namespace SambarreyDart.Presentation.Device;

/// <summary>
/// Règles pures qui déduisent le rôle de l'appareil et la place disponible. Toutes les
/// longueurs sont en unités indépendantes de la densité (dp Android, points iOS).
/// </summary>
public static class DeviceProfiles
{
    /// <summary>Par défaut la tablette : c'est l'appareil de référence, et les aperçus y restent.</summary>
    public const DeviceProfile Default = DeviceProfile.Tablet;

    /// <summary>Seuil habituel entre téléphone et tablette : 600 sur le plus petit côté.</summary>
    public const int TabletMinWidth = 600;

    /// <summary>En dessous, la largeur ne permet plus les mises en page à deux colonnes.</summary>
    public const int CompactWidth = 720;

    /// <summary>Marge des écrans quand la place manque.</summary>
    public const double CompactScreenPadding = 12;

    /// <summary>Marge des écrans au large.</summary>
    public const double WideScreenPadding = 24;

    /// <summary>Part de la largeur que prend un dialogue quand la place manque.</summary>
    public const double CompactDialogWidthFraction = 0.97;

    /// <summary>
    /// Le plus petit côté ne dépend pas de la rotation : un téléphone reste un
    /// téléphone en paysage, là où la largeur seule le ferait passer pour une
    /// tablette dès qu'on le tourne.
    /// </summary>
    public static DeviceProfile Of(double smallestScreenWidth) =>
        smallestScreenWidth >= TabletMinWidth ? DeviceProfile.Tablet : DeviceProfile.Phone;

    /// <summary>Rôle de l'appareil décrit par <paramref name="device"/>.</summary>
    public static DeviceProfile Of(IDeviceInfoProvider device) => Of(device.SmallestScreenWidth);

    /// <summary>
    /// Largeur disponible trop étroite pour les mises en page à deux colonnes.
    ///
    /// Distinct de <see cref="DeviceProfile"/> : le profil dit ce que l'appareil a le droit de
    /// faire, ceci dit seulement combien de place il y a maintenant. Un téléphone
    /// posé en paysage est large, une tablette en portrait est étroite.
    /// </summary>
    public static bool IsCompactWidth(double screenWidth) => screenWidth < CompactWidth;

    /// <summary>Marge des écrans : au large sur tablette, resserrée dès que la place manque.</summary>
    public static double ScreenPadding(double screenWidth) =>
        IsCompactWidth(screenWidth) ? CompactScreenPadding : WideScreenPadding;

    /// <summary>Largeur d'un dialogue : quasi plein écran quand il n'y a pas la place de faire mieux.</summary>
    public static double DialogWidthFraction(double screenWidth, double wide) =>
        IsCompactWidth(screenWidth) ? CompactDialogWidthFraction : wide;
}
