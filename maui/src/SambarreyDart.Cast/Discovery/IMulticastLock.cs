namespace SambarreyDart.Cast.Discovery;

/// <summary>
/// Point d'extension plateforme autour de la découverte.
///
/// Sur Android, le Wi-Fi filtre la multidiffusion pour économiser la batterie tant
/// qu'aucune app ne tient un <c>WifiManager.MulticastLock</c> : l'app le prend ici
/// et le rend quand l'objet renvoyé est libéré. Sur iOS il n'y a rien à faire.
/// </summary>
public interface IMulticastLock
{
    /// <summary>Prend le verrou pour la durée d'une recherche ; le libérer le rend.</summary>
    IDisposable Acquire();
}
