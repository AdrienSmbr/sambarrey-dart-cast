namespace SambarreyDart.Presentation.Device;

/// <summary>
/// À quoi sert l'appareil sur lequel tourne l'app.
///
/// Ce n'est pas une question de taille d'écran mais de rôle : la tablette est la
/// table de marque (elle tient la base, les règles et le classement publié), le
/// téléphone n'est qu'une télécommande pour la télé. Deux conséquences qu'aucune
/// mise en page ne peut rattraper :
///
/// - un téléphone ne démarre pas de partie sans Chromecast, sinon on jouerait une
///   partie entière dans une base qui n'est pas celle de la maison ;
/// - le classement d'un téléphone ne reflète que sa propre base, il n'a donc rien
///   à publier ni à consulter en ligne. Seule la tablette fait autorité.
/// </summary>
public enum DeviceProfile
{
    /// <summary>Table de marque : écran de jeu complet, classement en ligne, partie autonome.</summary>
    Tablet,

    /// <summary>Télécommande : pavé de saisie, partie castée obligatoire, classement local.</summary>
    Phone,
}

public static class DeviceProfileExtensions
{
    public static bool IsPhone(this DeviceProfile profile) => profile == DeviceProfile.Phone;

    public static bool IsTablet(this DeviceProfile profile) => profile == DeviceProfile.Tablet;
}
