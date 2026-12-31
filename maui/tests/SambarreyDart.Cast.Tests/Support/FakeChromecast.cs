using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Tests.Support;

/// <summary>Application en cours d'exécution sur le faux Chromecast.</summary>
internal sealed record FakeApplication(string AppId, string SessionId, string TransportId)
{
    public List<string> Namespaces { get; } = new();
}

/// <summary>Message applicatif reçu par la fausse page receiver.</summary>
internal sealed record FakeApplicationMessage(string Namespace, string SourceId, string TransportId, string Payload);

/// <summary>
/// Faux Chromecast en boucle locale : un serveur TLS au certificat auto-signé qui
/// parle le protocole Cast v2 côté récepteur, et qui note tout ce qu'il reçoit.
/// </summary>
internal sealed class FakeChromecast : IAsyncDisposable
{
    private const string Platform = "receiver-0";

    private static readonly Lazy<X509Certificate2> Certificate = new(CreateCertificate);

    private readonly object _sync = new();
    private readonly List<Connection> _connections = new();
    private readonly List<CastMessage> _received = new();
    private readonly List<FakeApplicationMessage> _applicationMessages = new();
    private readonly List<FakeApplication> _applications = new();
    private readonly List<string> _stoppedSessions = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _listening;
    private int _sessionCounter;
    private int _connectionCount;
    private int _launchCount;
    private int _pingCount;
    private int _pongCount;

    private FakeChromecast()
    {
    }

    /// <summary>Port d'écoute, conservé d'un redémarrage à l'autre.</summary>
    public int Port { get; private set; }

    public CastDevice Device => new("fake-chromecast", "Télé du salon", "127.0.0.1", Port, "Chromecast");

    /// <summary>Répondre PONG aux PING de l'émetteur.</summary>
    public volatile bool AnswerPings = true;

    /// <summary>Ne plus rien traiter ni répondre : la liaison a l'air vivante mais l'appareil se tait.</summary>
    public volatile bool Frozen;

    /// <summary>Raison du LAUNCH_ERROR à opposer à tout lancement, <c>null</c> pour accepter.</summary>
    public volatile string? LaunchError;

    /// <summary>Nombre de lancements à refuser d'abord par un LAUNCH_ERROR « CANCELLED ».</summary>
    public int CancelledLaunches;

    /// <summary>Temps de chargement de la page avant la réponse au LAUNCH.</summary>
    public TimeSpan LaunchDelay = TimeSpan.Zero;

    /// <summary>
    /// Délai après lequel la page déclare ses canaux, comme une vraie page qui finit
    /// de charger. <c>null</c> : déclarés dès le lancement. Négatif : jamais.
    /// </summary>
    public TimeSpan? NamespaceDelay;

    public int ConnectionCount => Volatile.Read(ref _connectionCount);

    public int LaunchCount => Volatile.Read(ref _launchCount);

    public int PingCount => Volatile.Read(ref _pingCount);

    public int PongCount => Volatile.Read(ref _pongCount);

    public int StopCount
    {
        get
        {
            lock (_sync) return _stoppedSessions.Count;
        }
    }

    public IReadOnlyList<string> StoppedSessions
    {
        get
        {
            lock (_sync) return _stoppedSessions.ToArray();
        }
    }

    public IReadOnlyList<CastMessage> Received
    {
        get
        {
            lock (_sync) return _received.ToArray();
        }
    }

    /// <summary>Messages de contrôle reçus, hors battement de coeur.</summary>
    public IReadOnlyList<CastMessage> ReceivedControl =>
        Received.Where(message => message.Namespace != CastNamespaces.Heartbeat
                                  && message.Namespace.StartsWith("urn:x-cast:com.google.cast.", StringComparison.Ordinal))
            .ToArray();

    /// <summary>Messages arrivés jusqu'à la page receiver, c'est-à-dire après un CONNECT vers elle.</summary>
    public IReadOnlyList<FakeApplicationMessage> ApplicationMessages
    {
        get
        {
            lock (_sync) return _applicationMessages.ToArray();
        }
    }

    public IReadOnlyList<FakeApplication> Applications
    {
        get
        {
            lock (_sync) return _applications.ToArray();
        }
    }

    public static FakeChromecast Start()
    {
        var fake = new FakeChromecast();
        fake.Listen();
        return fake;
    }

    /// <summary>Un port de la boucle locale où personne n'écoute.</summary>
    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>(Re)met le Chromecast en écoute, sur le même port qu'avant s'il a déjà tourné.</summary>
    public void Listen()
    {
        var listener = new TcpListener(IPAddress.Loopback, Port);
        listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Start();
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var listening = new CancellationTokenSource();
        _listener = listener;
        _listening = listening;
        _ = Task.Run(() => AcceptLoopAsync(listener, listening.Token));
    }

    /// <summary>Panne de Wi-Fi : l'appareil devient injoignable, mais ses applications continuent de tourner.</summary>
    public void GoOffline()
    {
        _listening?.Cancel();
        _listener?.Stop();
        _listener = null;
        DropConnections();
    }

    /// <summary>Débranche le Chromecast : injoignable, et ses applications sont perdues.</summary>
    public void Unplug()
    {
        GoOffline();
        lock (_sync) _applications.Clear();
    }

    /// <summary>Coupe net toutes les connexions en cours ; l'appareil reste joignable.</summary>
    public void DropConnections()
    {
        Connection[] connections;
        lock (_sync)
        {
            connections = _connections.ToArray();
            _connections.Clear();
        }

        foreach (var connection in connections) connection.Dispose();
    }

    /// <summary>Fait tourner une application avant toute connexion, pour les rattachements.</summary>
    public FakeApplication PreloadApplication(string appId = CastDefaults.ApplicationId, bool withNamespace = true)
    {
        lock (_sync)
        {
            var application = NewApplication(appId);
            if (withNamespace) application.Namespaces.Add(CastDefaults.Namespace);
            _applications.Clear();
            _applications.Add(application);
            return application;
        }
    }

    /// <summary>Quelqu'un d'autre prend la télé : la page receiver est arrêtée côté appareil.</summary>
    public async Task CloseApplicationAsync()
    {
        FakeApplication[] closed;
        lock (_sync)
        {
            closed = _applications.ToArray();
            _applications.Clear();
        }

        foreach (var connection in Connections())
        {
            foreach (var application in closed)
            {
                if (connection.IsConnectedTo(application.TransportId))
                {
                    await connection.SendAsync(application.TransportId, "sender-0", CastNamespaces.Connection, "{\"type\":\"CLOSE\"}");
                }
            }
        }

        await BroadcastStatusAsync();
    }

    /// <summary>La page receiver écrit à l'émetteur.</summary>
    public async Task SendFromApplicationAsync(string @namespace, string payload)
    {
        var application = Applications.Single();
        foreach (var connection in Connections())
        {
            if (connection.IsConnectedTo(application.TransportId))
            {
                await connection.SendAsync(application.TransportId, "sender-0", @namespace, payload);
            }
        }
    }

    /// <summary>L'appareil vérifie que l'émetteur est vivant.</summary>
    public async Task SendPingAsync()
    {
        foreach (var connection in Connections())
        {
            await connection.SendAsync(Platform, "sender-0", CastNamespaces.Heartbeat, "{\"type\":\"PING\"}");
        }
    }

    public ValueTask DisposeAsync()
    {
        _listening?.Cancel();
        _listener?.Stop();
        DropConnections();
        return ValueTask.CompletedTask;
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=faux-chromecast", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Aller-retour PKCS#12 : la clé privée devient utilisable par le serveur TLS sur toutes les plateformes.
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    private Connection[] Connections()
    {
        lock (_sync) return _connections.ToArray();
    }

    private FakeApplication NewApplication(string appId)
    {
        var number = Interlocked.Increment(ref _sessionCounter);
        return new FakeApplication(appId, $"session-{number}", $"transport-{number}");
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (Exception)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client, cancellationToken), CancellationToken.None);
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        Connection? connection = null;
        try
        {
            client.NoDelay = true;
            var stream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
            await stream.AuthenticateAsServerAsync(Certificate.Value, clientCertificateRequired: false, checkCertificateRevocation: false);

            connection = new Connection(client, stream);
            lock (_sync) _connections.Add(connection);
            Interlocked.Increment(ref _connectionCount);

            while (!cancellationToken.IsCancellationRequested)
            {
                var message = await CastFraming.ReadAsync(stream, cancellationToken);
                if (message is null) break;

                lock (_sync) _received.Add(message);
                if (Frozen) continue;
                await HandleAsync(connection, message);
            }
        }
        catch (Exception)
        {
            // Connexion coupée : c'est le quotidien d'un faux Chromecast.
        }
        finally
        {
            if (connection is not null)
            {
                lock (_sync) _connections.Remove(connection);
                connection.Dispose();
            }
            else
            {
                client.Dispose();
            }
        }
    }

    private async Task HandleAsync(Connection connection, CastMessage message)
    {
        switch (message.Namespace)
        {
            case CastNamespaces.Connection:
                var connectionType = ReadType(message.PayloadUtf8, out _);
                if (connectionType == "CONNECT") connection.Connect(message.DestinationId);
                else if (connectionType == "CLOSE") connection.Close(message.DestinationId);
                return;

            case CastNamespaces.Heartbeat:
                var heartbeatType = ReadType(message.PayloadUtf8, out _);
                if (heartbeatType == "PING")
                {
                    Interlocked.Increment(ref _pingCount);
                    if (AnswerPings)
                    {
                        await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Heartbeat, "{\"type\":\"PONG\"}");
                    }
                }
                else if (heartbeatType == "PONG")
                {
                    Interlocked.Increment(ref _pongCount);
                }

                return;

            case CastNamespaces.Receiver:
                // Comme le vrai : sans CONNECT préalable vers la plateforme, les requêtes sont ignorées.
                if (!connection.IsConnectedTo(Platform)) return;
                await HandleReceiverAsync(connection, message);
                return;

            default:
                // Un message applicatif n'atteint la page que si l'émetteur s'est connecté à elle.
                bool delivered;
                lock (_sync)
                {
                    delivered = _applications.Any(application => application.TransportId == message.DestinationId)
                                && connection.IsConnectedTo(message.DestinationId);
                    if (delivered)
                    {
                        _applicationMessages.Add(new FakeApplicationMessage(
                            message.Namespace,
                            message.SourceId,
                            message.DestinationId,
                            message.PayloadUtf8 ?? ""));
                    }
                }

                return;
        }
    }

    private async Task HandleReceiverAsync(Connection connection, CastMessage message)
    {
        var type = ReadType(message.PayloadUtf8, out var root);
        var requestId = root.TryGetProperty("requestId", out var id) ? id.GetInt32() : 0;

        switch (type)
        {
            case "GET_STATUS":
                await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver, StatusJson(requestId));
                return;

            case "LAUNCH":
                Interlocked.Increment(ref _launchCount);
                if (Interlocked.Decrement(ref CancelledLaunches) >= 0)
                {
                    await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver,
                        $"{{\"type\":\"LAUNCH_ERROR\",\"reason\":\"CANCELLED\",\"requestId\":{requestId}}}");
                    return;
                }

                if (LaunchError is { } reason)
                {
                    await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver,
                        $"{{\"type\":\"LAUNCH_ERROR\",\"reason\":\"{reason}\",\"requestId\":{requestId}}}");
                    return;
                }

                if (LaunchDelay > TimeSpan.Zero) await Task.Delay(LaunchDelay);

                var application = NewApplication(root.GetProperty("appId").GetString()!);
                var namespaceDelay = NamespaceDelay;
                if (namespaceDelay is null) application.Namespaces.Add(CastDefaults.Namespace);
                lock (_sync)
                {
                    // Un Chromecast ne fait tourner qu'une application à la fois.
                    _applications.Clear();
                    _applications.Add(application);
                }

                await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver, StatusJson(requestId));

                if (namespaceDelay is { } delay && delay >= TimeSpan.Zero)
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(delay);
                        lock (_sync) application.Namespaces.Add(CastDefaults.Namespace);
                        await BroadcastStatusAsync();
                    });
                }

                return;

            case "STOP":
                var sessionId = root.TryGetProperty("sessionId", out var session) ? session.GetString() : null;
                FakeApplication? stopped;
                lock (_sync)
                {
                    stopped = _applications.FirstOrDefault(candidate => candidate.SessionId == sessionId);
                    if (stopped is not null)
                    {
                        _applications.Remove(stopped);
                        _stoppedSessions.Add(stopped.SessionId);
                    }
                }

                if (stopped is null)
                {
                    await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver,
                        $"{{\"type\":\"INVALID_REQUEST\",\"reason\":\"INVALID_SESSION_ID\",\"requestId\":{requestId}}}");
                    return;
                }

                if (connection.IsConnectedTo(stopped.TransportId))
                {
                    await connection.SendAsync(stopped.TransportId, message.SourceId, CastNamespaces.Connection, "{\"type\":\"CLOSE\"}");
                }

                await connection.SendAsync(Platform, message.SourceId, CastNamespaces.Receiver, StatusJson(requestId));
                return;
        }
    }

    private async Task BroadcastStatusAsync()
    {
        var status = StatusJson(0);
        foreach (var connection in Connections())
        {
            try
            {
                await connection.SendAsync(Platform, "*", CastNamespaces.Receiver, status);
            }
            catch (Exception)
            {
                // Connexion partie entre-temps.
            }
        }
    }

    /// <summary>RECEIVER_STATUS au format d'un vrai Chromecast.</summary>
    private string StatusJson(int requestId)
    {
        var builder = new StringBuilder();
        builder.Append("{\"requestId\":").Append(requestId).Append(",\"status\":{");
        lock (_sync)
        {
            if (_applications.Count > 0)
            {
                builder.Append("\"applications\":[");
                for (var i = 0; i < _applications.Count; i++)
                {
                    var application = _applications[i];
                    if (i > 0) builder.Append(',');
                    builder.Append("{\"appId\":\"").Append(application.AppId)
                        .Append("\",\"displayName\":\"SambarreyDart\",\"isIdleScreen\":false,\"namespaces\":[")
                        .Append(string.Join(",", application.Namespaces.Select(name => $"{{\"name\":\"{name}\"}}")))
                        .Append("],\"sessionId\":\"").Append(application.SessionId)
                        .Append("\",\"statusText\":\"\",\"transportId\":\"").Append(application.TransportId)
                        .Append("\"}");
                }

                builder.Append("],");
            }
        }

        builder.Append("\"volume\":{\"controlType\":\"attenuation\",\"level\":1.0,\"muted\":false,\"stepInterval\":0.05}},\"type\":\"RECEIVER_STATUS\"}");
        return builder.ToString();
    }

    private static string? ReadType(string? payload, out JsonElement root)
    {
        root = default;
        if (payload is null) return null;
        using var document = JsonDocument.Parse(payload);
        root = document.RootElement.Clone();
        return root.TryGetProperty("type", out var type) ? type.GetString() : null;
    }

    /// <summary>Une connexion d'émetteur, avec ses connexions virtuelles ouvertes.</summary>
    private sealed class Connection : IDisposable
    {
        private readonly TcpClient _client;
        private readonly SslStream _stream;
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private readonly HashSet<string> _virtualConnections = new();

        public Connection(TcpClient client, SslStream stream)
        {
            _client = client;
            _stream = stream;
        }

        public void Connect(string destinationId)
        {
            lock (_virtualConnections) _virtualConnections.Add(destinationId);
        }

        public void Close(string destinationId)
        {
            lock (_virtualConnections) _virtualConnections.Remove(destinationId);
        }

        public bool IsConnectedTo(string destinationId)
        {
            lock (_virtualConnections) return _virtualConnections.Contains(destinationId);
        }

        public async Task SendAsync(string sourceId, string destinationId, string @namespace, string payload)
        {
            await _writeLock.WaitAsync();
            try
            {
                await CastFraming.WriteAsync(_stream, CastMessage.Text(sourceId, destinationId, @namespace, payload), CancellationToken.None);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        public void Dispose()
        {
            try
            {
                _stream.Dispose();
            }
            catch (Exception)
            {
                // Fermeture au mieux.
            }

            _client.Dispose();
        }
    }
}
