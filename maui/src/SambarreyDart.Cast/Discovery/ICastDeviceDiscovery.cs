namespace SambarreyDart.Cast.Discovery;

/// <summary>Recherche des appareils Cast du réseau local.</summary>
public interface ICastDeviceDiscovery
{
    /// <summary>
    /// Cherche les appareils pendant <paramref name="duration"/>.
    ///
    /// Ne lève jamais d'exception : sans réseau, la liste est simplement vide. Une
    /// annulation rend ce qui a déjà été trouvé.
    /// </summary>
    /// <param name="duration">Durée de l'écoute. Quelques secondes suffisent sur un réseau domestique.</param>
    /// <param name="progress">Prévenu à chaque appareil trouvé, pour remplir la liste au fil de l'eau.</param>
    /// <param name="cancellationToken">Arrête la recherche avant la fin.</param>
    /// <returns>Les appareils trouvés, sans doublon, dans l'ordre de leur découverte.</returns>
    Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        TimeSpan duration,
        IProgress<CastDevice>? progress = null,
        CancellationToken cancellationToken = default);
}
