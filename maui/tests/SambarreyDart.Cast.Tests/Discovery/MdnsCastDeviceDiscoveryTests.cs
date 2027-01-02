using System.Net;
using System.Net.Sockets;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Discovery.Mdns;
using SambarreyDart.Cast.Tests.Support;

namespace SambarreyDart.Cast.Tests.Discovery;

/// <summary>
/// Découverte de bout en bout, en boucle locale : un faux répondeur mDNS reçoit la
/// question en UDP et répond à l'émetteur, comme le fait un Chromecast pour une
/// question venue d'un port éphémère.
/// </summary>
public class MdnsCastDeviceDiscoveryTests
{
    private const string Service = "_googlecast._tcp.local";

    [Fact]
    public async Task Trouve_les_appareils_qui_repondent_sans_doublon()
    {
        await using var responder = new FakeMdnsResponder(
            Response("Chromecast-aaaa", "aaaa", "Télé du salon", "192.168.1.42"),
            Response("Chromecast-bbbb", "bbbb", "Bureau", "192.168.1.43"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));
        var reported = new SynchronousProgress();

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(600), reported);

        Assert.Equal(new[] { "Bureau", "Télé du salon" }, devices.Select(device => device.Name).Order());
        Assert.Equal(devices, reported.Devices);
        Assert.True(responder.QueryCount >= 2, "la question doit être répétée");
        Assert.All(responder.Queries, query => Assert.Equal(Convert.ToHexString(MdnsQuery.Build(Service)), query));

        var salon = devices.Single(device => device.Name == "Télé du salon");
        Assert.Equal(new CastDevice("aaaa", "Télé du salon", "192.168.1.42", 8009, "Chromecast"), salon);
    }

    [Fact]
    public async Task Reseau_vide_donne_une_liste_vide()
    {
        await using var responder = new FakeMdnsResponder();
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(200));

        Assert.Empty(devices);
    }

    [Fact]
    public async Task Du_bruit_sur_le_reseau_ne_gene_pas_la_recherche()
    {
        await using var responder = new FakeMdnsResponder(
            new byte[] { 1, 2, 3 },
            MdnsQuery.Build(Service),
            Response("Chromecast-aaaa", "aaaa", "Salon", "192.168.1.42"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(400));

        Assert.Equal("Salon", Assert.Single(devices).Name);
    }

    [Fact]
    public async Task Un_appareil_sans_TXT_est_garde_en_fin_de_recherche()
    {
        const string instance = "Chromecast-cccc._googlecast._tcp.local";
        await using var responder = new FakeMdnsResponder(
            new DnsPacketBuilder().Ptr(Service, instance).Srv(instance, "cccc.local", 8009).Build());
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(300));

        var device = Assert.Single(devices);
        Assert.Equal("Chromecast-cccc", device.Name);
        Assert.Equal("127.0.0.1", device.Host);
    }

    [Fact]
    public async Task Le_verrou_de_multidiffusion_est_pris_puis_rendu()
    {
        await using var responder = new FakeMdnsResponder();
        var multicastLock = new RecordingLock();
        var discovery = responder.CreateDiscovery(TimeSpan.FromMilliseconds(50), multicastLock);

        await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(150));

        Assert.Equal(1, multicastLock.Acquired);
        Assert.Equal(1, multicastLock.Released);
    }

    [Fact]
    public async Task Un_verrou_defaillant_ne_leve_pas_d_exception()
    {
        await using var responder = new FakeMdnsResponder();
        var discovery = responder.CreateDiscovery(TimeSpan.FromMilliseconds(50), new FailingLock());

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(150));

        Assert.Empty(devices);
    }

    [Fact]
    public async Task L_annulation_rend_ce_qui_a_deja_ete_trouve()
    {
        await using var responder = new FakeMdnsResponder(Response("Chromecast-aaaa", "aaaa", "Salon", "192.168.1.42"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));
        using var cancellation = new CancellationTokenSource();
        var reported = new SynchronousProgress(_ => cancellation.Cancel());

        var started = Environment.TickCount64;
        var devices = await discovery.DiscoverAsync(TimeSpan.FromSeconds(30), reported, cancellation.Token);

        Assert.Equal("Salon", Assert.Single(devices).Name);
        Assert.True(Environment.TickCount64 - started < 10_000, "l'annulation doit écourter la recherche");
    }

    [Fact]
    public async Task Deja_annulee_ou_duree_nulle_ne_cherche_pas()
    {
        await using var responder = new FakeMdnsResponder(Response("Chromecast-aaaa", "aaaa", "Salon", "192.168.1.42"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));

        Assert.Empty(await discovery.DiscoverAsync(TimeSpan.Zero));
        Assert.Empty(await discovery.DiscoverAsync(TimeSpan.FromSeconds(5), null, new CancellationToken(canceled: true)));
        Assert.Equal(0, responder.QueryCount);
    }

    [Fact]
    public async Task Un_abonne_qui_plante_n_arrete_pas_la_recherche()
    {
        await using var responder = new FakeMdnsResponder(
            Response("Chromecast-aaaa", "aaaa", "Salon", "192.168.1.42"),
            Response("Chromecast-bbbb", "bbbb", "Bureau", "192.168.1.43"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));
        var reported = new SynchronousProgress(_ => throw new InvalidOperationException("abonné défaillant"));

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(400), reported);

        Assert.Equal(2, devices.Count);
    }

    [Fact]
    public async Task Retrouve_un_appareil_memorise_par_son_identifiant_et_s_arrete_aussitot()
    {
        await using var responder = new FakeMdnsResponder(
            Response("Chromecast-aaaa", "aaaa", "Salon", "192.168.1.42"),
            Response("Chromecast-bbbb", "bbbb", "Bureau", "192.168.1.99"));
        var discovery = responder.CreateDiscovery(queryInterval: TimeSpan.FromMilliseconds(50));

        var started = Environment.TickCount64;
        var device = await discovery.FindByIdAsync("BBBB", TimeSpan.FromSeconds(30));

        Assert.NotNull(device);
        Assert.Equal("192.168.1.99", device.Host);
        Assert.True(Environment.TickCount64 - started < 10_000, "la recherche doit s'arrêter dès l'appareil trouvé");
        Assert.Null(await discovery.FindByIdAsync("inconnu", TimeSpan.FromMilliseconds(200)));
        Assert.Null(await discovery.FindByIdAsync("", TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public async Task La_vraie_multidiffusion_ne_leve_jamais_d_exception_meme_sans_reseau()
    {
        // Sur la machine de test il n'y a ni Chromecast ni, peut-être, de réseau :
        // on vérifie seulement la promesse « jamais d'exception ».
        var discovery = new MdnsCastDeviceDiscovery();

        var devices = await discovery.DiscoverAsync(TimeSpan.FromMilliseconds(300));

        Assert.NotNull(devices);
    }

    private static byte[] Response(string instanceLabel, string id, string friendlyName, string address)
    {
        var instance = $"{instanceLabel}.{Service}";
        var host = $"{id}.local";
        return new DnsPacketBuilder()
            .Ptr(Service, instance)
            .Txt(instance, $"id={id}", $"fn={friendlyName}", "md=Chromecast")
            .Srv(instance, host, 8009)
            .A(host, address)
            .Build();
    }

    /// <summary>Répondeur mDNS de test : à chaque question reçue, renvoie ses paquets à l'émetteur.</summary>
    private sealed class FakeMdnsResponder : IAsyncDisposable
    {
        private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        private readonly CancellationTokenSource _stop = new();
        private readonly byte[][] _responses;
        private readonly List<string> _queries = new();
        private readonly Task _loop;

        public FakeMdnsResponder(params byte[][] responses)
        {
            _responses = responses;
            _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            _loop = Task.Run(LoopAsync);
        }

        public int QueryCount
        {
            get
            {
                lock (_queries) return _queries.Count;
            }
        }

        public IReadOnlyList<string> Queries
        {
            get
            {
                lock (_queries) return _queries.ToArray();
            }
        }

        public MdnsCastDeviceDiscovery CreateDiscovery(TimeSpan queryInterval, IMulticastLock? multicastLock = null) =>
            new(multicastLock, new MdnsDiscoverySettings
            {
                QueryEndPoint = (IPEndPoint)_socket.LocalEndPoint!,
                LocalAddresses = new[] { IPAddress.Loopback },
                QueryInterval = queryInterval,
                ListenOnMulticastGroup = false,
            });

        public async ValueTask DisposeAsync()
        {
            _stop.Cancel();
            _socket.Dispose();
            await _loop;
        }

        private async Task LoopAsync()
        {
            var buffer = new byte[2048];
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    var received = await _socket.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), _stop.Token);
                    lock (_queries) _queries.Add(Convert.ToHexString(buffer.AsSpan(0, received.ReceivedBytes)));
                    foreach (var response in _responses)
                    {
                        await _socket.SendToAsync(response, SocketFlags.None, received.RemoteEndPoint, _stop.Token);
                    }
                }
            }
            catch (Exception)
            {
                // Arrêt du répondeur.
            }
        }
    }

    private sealed class SynchronousProgress : IProgress<CastDevice>
    {
        private readonly Action<CastDevice>? _onReport;
        private readonly List<CastDevice> _devices = new();

        public SynchronousProgress(Action<CastDevice>? onReport = null) => _onReport = onReport;

        public IReadOnlyList<CastDevice> Devices
        {
            get
            {
                lock (_devices) return _devices.ToArray();
            }
        }

        public void Report(CastDevice value)
        {
            lock (_devices) _devices.Add(value);
            _onReport?.Invoke(value);
        }
    }

    private sealed class RecordingLock : IMulticastLock
    {
        public int Acquired;
        public int Released;

        public IDisposable Acquire()
        {
            Interlocked.Increment(ref Acquired);
            return new Releaser(this);
        }

        private sealed class Releaser : IDisposable
        {
            private readonly RecordingLock _owner;

            public Releaser(RecordingLock owner) => _owner = owner;

            public void Dispose() => Interlocked.Increment(ref _owner.Released);
        }
    }

    private sealed class FailingLock : IMulticastLock
    {
        public IDisposable Acquire() => throw new InvalidOperationException("pas de Wi-Fi");
    }
}
