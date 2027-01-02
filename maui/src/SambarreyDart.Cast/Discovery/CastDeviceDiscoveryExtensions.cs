namespace SambarreyDart.Cast.Discovery;

/// <summary>Aides autour de la découverte.</summary>
public static class CastDeviceDiscoveryExtensions
{
    /// <summary>
    /// Retrouve un appareil mémorisé à sa nouvelle adresse.
    ///
    /// L'adresse IP d'un Chromecast change au gré de la box : quand l'appareil
    /// mémorisé ne répond plus à son ancienne adresse, on le recherche par son
    /// identifiant, qui lui ne change pas. La recherche s'arrête dès qu'il est trouvé.
    /// </summary>
    /// <returns>L'appareil avec son adresse actuelle, ou <c>null</c> s'il n'est pas sur le réseau.</returns>
    public static async Task<CastDevice?> FindByIdAsync(
        this ICastDeviceDiscovery discovery,
        string deviceId,
        TimeSpan duration,
        CancellationToken cancellationToken = default)
    {
        if (discovery is null || string.IsNullOrEmpty(deviceId)) return null;

        using var found = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CastDevice? match = null;
        var progress = new ImmediateProgress(device =>
        {
            if (match is not null || !string.Equals(device.Id, deviceId, StringComparison.OrdinalIgnoreCase)) return;
            match = device;
            try
            {
                found.Cancel();
            }
            catch (Exception)
            {
                // La recherche s'arrêtera à la fin de sa durée.
            }
        });

        try
        {
            var devices = await discovery.DiscoverAsync(duration, progress, found.Token).ConfigureAwait(false);
            if (match is not null) return match;
            foreach (var device in devices)
            {
                if (string.Equals(device.Id, deviceId, StringComparison.OrdinalIgnoreCase)) return device;
            }
        }
        catch (Exception)
        {
            // Une découverte tierce qui lèverait une exception ne doit pas remonter.
        }

        return match;
    }

    /// <summary>Progression appelée sur place, sans passer par le contexte de synchronisation.</summary>
    private sealed class ImmediateProgress : IProgress<CastDevice>
    {
        private readonly Action<CastDevice> _handler;

        public ImmediateProgress(Action<CastDevice> handler) => _handler = handler;

        public void Report(CastDevice value) => _handler(value);
    }
}
