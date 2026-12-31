namespace SambarreyDart.Presentation.Device;

/// <summary>
/// Dimensions de l'écran, fournies par l'app, en unités indépendantes de la densité
/// (dp Android, points iOS).
/// </summary>
public interface IDeviceInfoProvider
{
    /// <summary>Plus petit côté de l'écran : ne change pas quand on tourne l'appareil.</summary>
    double SmallestScreenWidth { get; }

    /// <summary>Largeur courante, qui suit la rotation.</summary>
    double ScreenWidth { get; }

    /// <summary>Levé quand la largeur courante change (rotation, fenêtre redimensionnée).</summary>
    event EventHandler? ScreenWidthChanged;
}
