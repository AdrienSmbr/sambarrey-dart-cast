using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using SambarreyDart.Cast.Discovery.Mdns;

namespace SambarreyDart.Cast.Discovery;

/// <summary>Réglages internes de la découverte, détournés par les tests vers la boucle locale.</summary>
internal sealed class MdnsDiscoverySettings
{
    /// <summary>Groupe de multidiffusion mDNS.</summary>
    public static readonly IPEndPoint MulticastEndPoint = new(IPAddress.Parse("224.0.0.251"), 5353);

    /// <summary>Destinataire des questions.</summary>
    public IPEndPoint QueryEndPoint { get; init; } = MulticastEndPoint;

    /// <summary>Adresses locales d'où partent les questions ; <c>null</c> pour toutes les interfaces IPv4 actives.</summary>
    public IReadOnlyList<IPAddress>? LocalAddresses { get; init; }

    /// <summary>La question est répétée à cette période : un paquet de multidiffusion se perd facilement en Wi-Fi.</summary>
    public TimeSpan QueryInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Écouter aussi le groupe de multidiffusion, pour les répondeurs qui ignorent la monodiffusion.</summary>
    public bool ListenOnMulticastGroup { get; init; } = true;
}

/// <summary>
/// Découverte des appareils Cast par mDNS (<c>_googlecast._tcp.local</c>), en UDP pur.
///
/// La question part d'un port éphémère, sur chaque interface IPv4 : les appareils
/// répondent alors directement à ce port (RFC 6762, 6.7), sans qu'on ait besoin
/// d'occuper le port 5353 que le système garde souvent pour lui. Une écoute du
/// groupe de multidiffusion s'y ajoute quand le système l'autorise.
///
/// Pas de bibliothèque tierce : le paquet Zeroconf tire System.Reactive et vise
/// les API réseau d'iOS récents, trop lourd et trop incertain pour un iPad sous
/// iOS 12.
/// </summary>
public sealed class MdnsCastDeviceDiscovery : ICastDeviceDiscovery
{
    private readonly IMulticastLock? _multicastLock;
    private readonly MdnsDiscoverySettings _settings;

    /// <param name="multicastLock">Verrou de multidiffusion de la plateforme (Android), <c>null</c> ailleurs.</param>
    public MdnsCastDeviceDiscovery(IMulticastLock? multicastLock = null)
        : this(multicastLock, new MdnsDiscoverySettings())
    {
    }

    internal MdnsCastDeviceDiscovery(IMulticastLock? multicastLock, MdnsDiscoverySettings settings)
    {
        _multicastLock = multicastLock;
        _settings = settings;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        TimeSpan duration,
        IProgress<CastDevice>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var scan = new Scan(progress);
        var sockets = new List<Socket>();
        IDisposable? lockHandle = null;

        try
        {
            if (cancellationToken.IsCancellationRequested || duration <= TimeSpan.Zero) return scan.Snapshot();

            lockHandle = _multicastLock?.Acquire();

            using var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            window.CancelAfter(duration);

            var localAddresses = _settings.LocalAddresses ?? GetLocalAddresses();
            var querySockets = OpenQuerySockets(localAddresses);
            sockets.AddRange(querySockets);
            if (_settings.ListenOnMulticastGroup && OpenGroupListener(localAddresses) is { } listener)
            {
                sockets.Add(listener);
            }

            var receivers = new List<Task>(sockets.Count);
            foreach (var socket in sockets) receivers.Add(ReceiveLoopAsync(socket, scan, window.Token));

            var query = MdnsQuery.Build(MdnsCastDeviceResolver.ServiceName);
            try
            {
                while (!window.IsCancellationRequested)
                {
                    foreach (var socket in querySockets)
                    {
                        try
                        {
                            await socket.SendToAsync(query, SocketFlags.None, _settings.QueryEndPoint, window.Token)
                                .ConfigureAwait(false);
                        }
                        catch (SocketException)
                        {
                            // Interface sans route vers le groupe : les autres feront l'affaire.
                        }
                    }

                    await Task.Delay(_settings.QueryInterval, window.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Fin de la fenêtre d'écoute, ou annulation par l'appelant.
            }

            CloseAll(sockets);
            await Task.WhenAll(receivers).ConfigureAwait(false);
            scan.Complete();
        }
        catch (Exception)
        {
            // Pas de réseau, pas de droits : la liste reste ce qu'elle est.
        }
        finally
        {
            CloseAll(sockets);
            try
            {
                lockHandle?.Dispose();
            }
            catch (Exception)
            {
                // Un verrou qui se rend mal ne doit pas faire échouer la recherche.
            }
        }

        return scan.Snapshot();
    }

    private static async Task ReceiveLoopAsync(Socket socket, Scan scan, CancellationToken cancellationToken)
    {
        var buffer = new byte[9000];
        var anySource = new IPEndPoint(IPAddress.Any, 0);
        var errors = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var received = await socket.ReceiveFromAsync(buffer, SocketFlags.None, anySource, cancellationToken)
                    .ConfigureAwait(false);
                if (!DnsMessage.TryParse(buffer.AsSpan(0, received.ReceivedBytes), out var message)) continue;
                if (!message.IsResponse) continue;

                scan.Add(message, (received.RemoteEndPoint as IPEndPoint)?.Address);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                // Une erreur passagère (réponse ICMP) ne doit pas arrêter l'écoute, une avalanche si.
                if (++errors > 20) return;
            }
            catch (Exception)
            {
                return;
            }
        }
    }

    /// <summary>Adresses IPv4 des interfaces actives, hors boucle locale.</summary>
    private static IReadOnlyList<IPAddress> GetLocalAddresses()
    {
        var addresses = new List<IPAddress>();
        try
        {
            foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    // Certaines plateformes mobiles ne savent pas dire si l'interface
                    // est active (« Unknown ») : on n'écarte que celles qui sont éteintes.
                    if (networkInterface.OperationalStatus == OperationalStatus.Down) continue;
                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (var unicast in networkInterface.GetIPProperties().UnicastAddresses)
                    {
                        var address = unicast.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(address)) continue;
                        if (!addresses.Contains(address)) addresses.Add(address);
                    }
                }
                catch (Exception)
                {
                    // Interface illisible : on passe à la suivante.
                }
            }
        }
        catch (Exception)
        {
            // Énumération impossible : on se rabat sur l'interface par défaut.
        }

        return addresses;
    }

    private List<Socket> OpenQuerySockets(IReadOnlyList<IPAddress> localAddresses)
    {
        var sockets = new List<Socket>();
        foreach (var address in localAddresses)
        {
            if (OpenQuerySocket(address) is { } socket) sockets.Add(socket);
        }

        // Aucune interface exploitable : on laisse le système choisir la route.
        if (sockets.Count == 0 && OpenQuerySocket(IPAddress.Any) is { } fallback) sockets.Add(fallback);
        return sockets;
    }

    private Socket? OpenQuerySocket(IPAddress localAddress)
    {
        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(localAddress, 0));

            if (IsMulticast(_settings.QueryEndPoint.Address))
            {
                socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
                if (!localAddress.Equals(IPAddress.Any))
                {
                    socket.SetSocketOption(
                        SocketOptionLevel.IP,
                        SocketOptionName.MulticastInterface,
                        localAddress.GetAddressBytes());
                }
            }

            return socket;
        }
        catch (Exception)
        {
            socket?.Dispose();
            return null;
        }
    }

    /// <summary>
    /// Écoute du groupe mDNS sur le port 5353, au mieux : le port est partagé avec le
    /// service mDNS du système quand celui-ci le permet, sinon on s'en passe.
    /// </summary>
    private Socket? OpenGroupListener(IReadOnlyList<IPAddress> localAddresses)
    {
        var group = _settings.QueryEndPoint;
        if (!IsMulticast(group.Address)) return null;

        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, group.Port));

            var joined = 0;
            foreach (var address in localAddresses)
            {
                try
                {
                    socket.SetSocketOption(
                        SocketOptionLevel.IP,
                        SocketOptionName.AddMembership,
                        new MulticastOption(group.Address, address));
                    joined++;
                }
                catch (SocketException)
                {
                    // Interface sans multidiffusion.
                }
            }

            if (joined == 0)
            {
                socket.SetSocketOption(
                    SocketOptionLevel.IP,
                    SocketOptionName.AddMembership,
                    new MulticastOption(group.Address));
            }

            return socket;
        }
        catch (Exception)
        {
            socket?.Dispose();
            return null;
        }
    }

    private static bool IsMulticast(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var first = address.GetAddressBytes()[0];
        return first is >= 224 and <= 239;
    }

    private static void CloseAll(List<Socket> sockets)
    {
        foreach (var socket in sockets)
        {
            try
            {
                socket.Dispose();
            }
            catch (Exception)
            {
                // Fermeture au mieux.
            }
        }
    }

    /// <summary>Ce qu'une recherche a trouvé jusqu'ici, partagé entre les écoutes de chaque interface.</summary>
    private sealed class Scan
    {
        private readonly object _sync = new();
        private readonly MdnsCastDeviceResolver _resolver = new();
        private readonly List<CastDevice> _found = new();
        private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);
        private readonly IProgress<CastDevice>? _progress;

        public Scan(IProgress<CastDevice>? progress) => _progress = progress;

        public void Add(DnsMessage message, IPAddress? source)
        {
            List<CastDevice> fresh;
            lock (_sync)
            {
                _resolver.Add(message, source);
                fresh = Collect(includePartial: false);
            }

            Report(fresh);
        }

        /// <summary>Fin de recherche : on garde aussi les appareils dont seul le nom d'instance est connu.</summary>
        public void Complete()
        {
            List<CastDevice> fresh;
            lock (_sync) fresh = Collect(includePartial: true);
            Report(fresh);
        }

        public IReadOnlyList<CastDevice> Snapshot()
        {
            lock (_sync) return _found.ToArray();
        }

        private List<CastDevice> Collect(bool includePartial)
        {
            var fresh = new List<CastDevice>();
            foreach (var device in _resolver.Resolve(includePartial))
            {
                if (!_ids.Add(device.Id)) continue;
                _found.Add(device);
                fresh.Add(device);
            }

            return fresh;
        }

        private void Report(List<CastDevice> devices)
        {
            if (_progress is null) return;
            foreach (var device in devices)
            {
                try
                {
                    _progress.Report(device);
                }
                catch (Exception)
                {
                    // Un abonné qui plante ne doit pas arrêter la recherche.
                }
            }
        }
    }
}
