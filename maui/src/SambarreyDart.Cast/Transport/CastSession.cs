using System.Collections.Concurrent;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Transport;

/// <summary>Pourquoi une session s'est terminée.</summary>
internal enum CastSessionEndReason
{
    /// <summary>Fermée par nous (déconnexion demandée, connexion abandonnée).</summary>
    Local,

    /// <summary>Liaison perdue : silence de l'appareil, erreur réseau, connexion fermée en face.</summary>
    TransportLost,

    /// <summary>La page receiver a été arrêtée sur l'appareil (quelqu'un d'autre a pris la télé).</summary>
    ApplicationClosed,
}

/// <summary>
/// Une session avec un appareil, de la poignée de main à la fermeture : la
/// connexion TLS, la connexion virtuelle vers la plateforme, le battement de
/// coeur, puis la connexion virtuelle vers la page receiver.
///
/// Une session ne se répare pas : à la moindre coupure elle se termine et prévient
/// son propriétaire, qui en ouvre une autre.
/// </summary>
internal sealed class CastSession
{
    private readonly CastChannel _channel;
    private readonly CastClientOptions _options;
    private readonly Action<CastSession, CastSessionEndReason>? _onEnded;
    private readonly Action<string, string>? _onMessage;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<ControlMessage>> _pendingRequests = new();
    private readonly object _statusLock = new();
    private readonly List<StatusWaiter> _statusWaiters = new();

    private ReceiverStatus? _lastStatus;
    private int _nextRequestId;
    private long _lastReceivedAt;
    private int _ended;
    private volatile bool _established;

    private CastSession(
        CastDevice device,
        CastChannel channel,
        CastClientOptions options,
        Action<CastSession, CastSessionEndReason>? onEnded,
        Action<string, string>? onMessage)
    {
        Device = device;
        _channel = channel;
        _options = options;
        _onEnded = onEnded;
        _onMessage = onMessage;
        _lastReceivedAt = Environment.TickCount64;
    }

    /// <summary>Appareil auquel la session est rattachée.</summary>
    public CastDevice Device { get; }

    /// <summary>Adresse de la page receiver sur la connexion : destinataire des messages applicatifs.</summary>
    public string TransportId { get; private set; } = "";

    /// <summary>Identifiant de la session côté appareil, nécessaire pour l'arrêter.</summary>
    public string SessionId { get; private set; } = "";

    /// <summary><c>true</c> si la page a été lancée par cette session, <c>false</c> si elle tournait déjà.</summary>
    public bool Launched { get; private set; }

    public bool IsEnded => Volatile.Read(ref _ended) != 0;

    /// <summary>Raison de la fin, valable seulement quand <see cref="IsEnded"/> est vrai.</summary>
    public CastSessionEndReason EndReason => (CastSessionEndReason)Math.Max(0, Volatile.Read(ref _ended) - 1);

    /// <summary>
    /// Ouvre une session prête à l'emploi : connexion, lecture de l'état de
    /// l'appareil, rattachement à notre application si elle tourne déjà ou
    /// lancement, puis ouverture du canal vers elle.
    /// </summary>
    /// <exception cref="CastConnectException">La session n'a pas pu être ouverte.</exception>
    /// <exception cref="OperationCanceledException">L'ouverture a été annulée.</exception>
    public static async Task<CastSession> EstablishAsync(
        CastDevice device,
        CastClientOptions options,
        CastLaunchPolicy policy,
        Action<CastSession, CastSessionEndReason>? onEnded,
        Action<string, string>? onMessage,
        CancellationToken cancellationToken)
    {
        CastChannel channel;
        try
        {
            channel = await CastChannel.OpenAsync(device.Host, device.Port, options.ConnectTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CastConnectException(
                CastConnectFailure.Unreachable,
                $"Appareil injoignable ({device.Host}:{device.Port}).",
                exception);
        }

        var session = new CastSession(device, channel, options, onEnded, onMessage);
        try
        {
            await session.OpenApplicationAsync(policy, cancellationToken).ConfigureAwait(false);
            return session;
        }
        catch (Exception exception)
        {
            session.End(CastSessionEndReason.Local);
            if (exception is CastConnectException) throw;
            if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
            throw new CastConnectException(
                CastConnectFailure.Protocol,
                "L'appareil n'a pas répondu comme attendu.",
                exception);
        }
    }

    /// <summary>Envoie un message texte à la page receiver. <c>false</c> si rien n'est parti.</summary>
    public async Task<bool> SendApplicationMessageAsync(string @namespace, string payload)
    {
        if (IsEnded || TransportId.Length == 0) return false;

        try
        {
            var message = CastMessage.Text(CastNamespaces.SenderId, TransportId, @namespace, payload);
            await _channel.SendAsync(message, _lifetime.Token).ConfigureAwait(false);
            return true;
        }
        catch (CastProtocolException)
        {
            // Message trop grand : refusé avant toute écriture, la liaison reste saine.
            return false;
        }
        catch (Exception)
        {
            End(CastSessionEndReason.TransportLost);
            return false;
        }
    }

    /// <summary>
    /// Ferme la session proprement. Avec <paramref name="stopReceiver"/>, la page
    /// receiver est arrêtée ; sinon on se contente de quitter la connexion et la
    /// page reste affichée.
    /// </summary>
    public async Task CloseAsync(bool stopReceiver, CancellationToken cancellationToken)
    {
        if (IsEnded) return;

        try
        {
            if (stopReceiver && SessionId.Length > 0)
            {
                try
                {
                    // On attend l'accusé de réception : fermer la connexion juste après
                    // l'écriture pourrait faire perdre le STOP.
                    var sessionId = SessionId;
                    await RequestAsync(id => CastPayloads.Stop(sessionId, id), _options.StopTimeout, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Pas d'accusé de réception : le STOP est parti ou la liaison est déjà tombée.
                }
            }
            else if (TransportId.Length > 0)
            {
                await SendAsync(CastNamespaces.Connection, TransportId, CastPayloads.Close).ConfigureAwait(false);
            }

            if (!IsEnded)
            {
                await SendAsync(CastNamespaces.Connection, CastNamespaces.PlatformId, CastPayloads.Close)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Fermeture au mieux : la connexion est coupée juste après de toute façon.
        }

        End(CastSessionEndReason.Local);
    }

    private async Task OpenApplicationAsync(CastLaunchPolicy policy, CancellationToken cancellationToken)
    {
        var connect = CastPayloads.Connect(_options.UserAgent);
        await SendAsync(CastNamespaces.Connection, CastNamespaces.PlatformId, connect).ConfigureAwait(false);

        _ = Task.Run(ReadLoopAsync, CancellationToken.None);
        _ = Task.Run(HeartbeatLoopAsync, CancellationToken.None);

        var reply = await RequestAsync(CastPayloads.GetStatus, _options.RequestTimeout, cancellationToken)
            .ConfigureAwait(false);
        var application = reply.Status?.FindApplication(_options.ApplicationId);

        if (application is null || application.TransportId.Length == 0)
        {
            if (policy == CastLaunchPolicy.JoinOnly)
            {
                throw new CastConnectException(
                    CastConnectFailure.ApplicationNotRunning,
                    "L'écran distant n'est pas lancé sur cet appareil.");
            }

            application = await LaunchAsync(cancellationToken).ConfigureAwait(false);
            Launched = true;
        }

        TransportId = application.TransportId;
        SessionId = application.SessionId;
        await SendAsync(CastNamespaces.Connection, TransportId, connect).ConfigureAwait(false);

        if (Launched) await WaitForReadyNamespaceAsync(application, cancellationToken).ConfigureAwait(false);

        _established = true;

        // Un état arrivé pendant l'ouverture a pu annoncer la fin de la session
        // avant qu'on ne sache laquelle surveiller.
        ReceiverStatus? latest;
        lock (_statusLock) latest = _lastStatus;
        if (latest is not null && SessionId.Length > 0 && !latest.HasSession(SessionId))
        {
            throw new CastConnectException(CastConnectFailure.Protocol, "La session s'est fermée pendant l'ouverture.");
        }
    }

    private async Task<ReceiverApplication> LaunchAsync(CancellationToken cancellationToken)
    {
        var appId = _options.ApplicationId;
        for (var attempt = 0; ; attempt++)
        {
            var reply = await RequestAsync(id => CastPayloads.Launch(appId, id), _options.LaunchTimeout, cancellationToken)
                .ConfigureAwait(false);

            if (reply.Type == CastPayloads.TypeReceiverStatus)
            {
                var application = reply.Status?.FindApplication(appId);
                if (application is { TransportId.Length: > 0 }) return application;

                // La réponse ne mentionne pas encore l'application : elle arrivera
                // dans une diffusion d'état.
                var status = await WaitForStatusAsync(
                        candidate => candidate.FindApplication(appId) is { TransportId.Length: > 0 },
                        _options.LaunchTimeout,
                        cancellationToken)
                    .ConfigureAwait(false);
                return status.FindApplication(appId)!;
            }

            // Un lancement « annulé » est passager (l'appareil était en train de
            // changer d'application) : il mérite une seconde chance, une seule.
            if (reply.Type == CastPayloads.TypeLaunchError && reply.Reason == CastPayloads.ReasonCancelled && attempt == 0)
            {
                continue;
            }

            throw new CastConnectException(
                CastConnectFailure.LaunchFailed,
                $"L'appareil a refusé de lancer l'écran distant ({reply.Reason ?? reply.Type}).");
        }
    }

    /// <summary>
    /// Après un lancement, attend que la page déclare notre canal. Sans réponse dans
    /// le délai on continue : au pire le premier message est perdu, et le suivant
    /// est un instantané complet qui remet tout d'aplomb.
    /// </summary>
    private async Task WaitForReadyNamespaceAsync(ReceiverApplication application, CancellationToken cancellationToken)
    {
        var expected = _options.ReadyNamespace;
        if (string.IsNullOrEmpty(expected) || application.Namespaces.Contains(expected)) return;

        var sessionId = SessionId;
        try
        {
            await WaitForStatusAsync(
                    status =>
                    {
                        foreach (var candidate in status.Applications)
                        {
                            if (candidate.SessionId == sessionId) return candidate.Namespaces.Contains(expected);
                        }

                        // Session disparue : inutile d'attendre, la suite le constatera.
                        return true;
                    },
                    _options.NamespaceReadyTimeout,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            Log("Canal non annoncé par la page receiver dans le délai, on continue.");
        }
    }

    private Task SendAsync(string @namespace, string destinationId, string payload) =>
        _channel.SendAsync(
            CastMessage.Text(CastNamespaces.SenderId, destinationId, @namespace, payload),
            _lifetime.Token);

    private async Task<ControlMessage> RequestAsync(
        Func<int, string> payloadFactory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var requestId = Interlocked.Increment(ref _nextRequestId);
        var completion = new TaskCompletionSource<ControlMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = completion;
        try
        {
            if (IsEnded) throw new IOException("Liaison Cast fermée.");
            await SendAsync(CastNamespaces.Receiver, CastNamespaces.PlatformId, payloadFactory(requestId))
                .ConfigureAwait(false);
            return await completion.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    private async Task<ReceiverStatus> WaitForStatusAsync(
        Func<ReceiverStatus, bool> predicate,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var waiter = new StatusWaiter(predicate);
        lock (_statusLock)
        {
            if (_lastStatus is not null && predicate(_lastStatus)) return _lastStatus;
            _statusWaiters.Add(waiter);
        }

        try
        {
            if (IsEnded) throw new IOException("Liaison Cast fermée.");
            return await waiter.Completion.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (_statusLock) _statusWaiters.Remove(waiter);
        }
    }

    private async Task ReadLoopAsync()
    {
        var reason = CastSessionEndReason.TransportLost;
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                var message = await _channel.ReceiveAsync(_lifetime.Token).ConfigureAwait(false);
                if (message is null) break;

                Volatile.Write(ref _lastReceivedAt, Environment.TickCount64);
                var end = await DispatchAsync(message).ConfigureAwait(false);
                if (end is { } endReason)
                {
                    reason = endReason;
                    break;
                }
            }
        }
        catch (Exception exception)
        {
            if (!IsEnded) Log($"Lecture Cast interrompue : {exception.Message}");
        }

        End(reason);
    }

    /// <summary>Traite un message reçu. Renvoie la raison de fin si ce message termine la session.</summary>
    private async Task<CastSessionEndReason?> DispatchAsync(CastMessage message)
    {
        switch (message.Namespace)
        {
            case CastNamespaces.Heartbeat:
                if (CastPayloads.ParseControl(message.PayloadUtf8)?.Type == CastPayloads.TypePing)
                {
                    var destination = message.SourceId.Length > 0 ? message.SourceId : CastNamespaces.PlatformId;
                    await SendAsync(CastNamespaces.Heartbeat, destination, CastPayloads.Pong).ConfigureAwait(false);
                }

                return null;

            case CastNamespaces.Connection:
                if (CastPayloads.ParseControl(message.PayloadUtf8)?.Type != CastPayloads.TypeClose) return null;

                // La plateforme ferme : toute la liaison est perdue. La page receiver
                // ferme : elle a été arrêtée, la liaison elle-même reste saine.
                if (message.SourceId == CastNamespaces.PlatformId) return CastSessionEndReason.TransportLost;
                if (_established && message.SourceId == TransportId) return CastSessionEndReason.ApplicationClosed;
                return null;

            case CastNamespaces.Receiver:
                return HandleReceiverMessage(CastPayloads.ParseControl(message.PayloadUtf8));

            default:
                if (message.PayloadUtf8 is not null && _onMessage is not null)
                {
                    try
                    {
                        _onMessage(message.Namespace, message.PayloadUtf8);
                    }
                    catch (Exception exception)
                    {
                        Log($"Traitement d'un message du receiver en échec : {exception.Message}");
                    }
                }

                return null;
        }
    }

    private CastSessionEndReason? HandleReceiverMessage(ControlMessage? control)
    {
        if (control is null) return null;

        if (control.Status is { } status)
        {
            lock (_statusLock)
            {
                _lastStatus = status;
                foreach (var waiter in _statusWaiters)
                {
                    if (waiter.Predicate(status)) waiter.Completion.TrySetResult(status);
                }
            }
        }

        if (control.RequestId is { } requestId && _pendingRequests.TryRemove(requestId, out var completion))
        {
            completion.TrySetResult(control);
        }

        // Notre session a disparu de l'état de l'appareil : une autre application a
        // pris la télé, ou la page a été arrêtée.
        if (control.Status is not null && _established && SessionId.Length > 0 && !control.Status.HasSession(SessionId))
        {
            return CastSessionEndReason.ApplicationClosed;
        }

        return null;
    }

    private async Task HeartbeatLoopAsync()
    {
        try
        {
            while (true)
            {
                await Task.Delay(_options.HeartbeatInterval, _lifetime.Token).ConfigureAwait(false);

                var silence = Environment.TickCount64 - Volatile.Read(ref _lastReceivedAt);
                if (silence > _options.HeartbeatTimeout.TotalMilliseconds)
                {
                    Log($"Appareil silencieux depuis {silence} ms : liaison considérée comme coupée.");
                    End(CastSessionEndReason.TransportLost);
                    return;
                }

                await SendAsync(CastNamespaces.Heartbeat, CastNamespaces.PlatformId, CastPayloads.Ping)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Session terminée.
        }
        catch (Exception)
        {
            End(CastSessionEndReason.TransportLost);
        }
    }

    private void End(CastSessionEndReason reason)
    {
        // La raison est rangée dans le drapeau lui-même : qui voit la session
        // terminée voit aussi pourquoi.
        if (Interlocked.CompareExchange(ref _ended, 1 + (int)reason, 0) != 0) return;

        try
        {
            _lifetime.Cancel();
        }
        catch (Exception)
        {
            // Une annulation qui échoue n'empêche pas de fermer.
        }

        var closed = new IOException("Liaison Cast fermée.");
        foreach (var pending in _pendingRequests.Values) pending.TrySetException(closed);
        lock (_statusLock)
        {
            foreach (var waiter in _statusWaiters) waiter.Completion.TrySetException(closed);
        }

        _channel.Dispose();

        if (reason == CastSessionEndReason.Local) return;
        try
        {
            _onEnded?.Invoke(this, reason);
        }
        catch (Exception exception)
        {
            Log($"Notification de fin de session en échec : {exception.Message}");
        }
    }

    private void Log(string message)
    {
        try
        {
            _options.Logger?.Invoke(message);
        }
        catch (Exception)
        {
            // Un journal défaillant ne doit rien casser.
        }
    }

    private sealed class StatusWaiter
    {
        public StatusWaiter(Func<ReceiverStatus, bool> predicate) => Predicate = predicate;

        public Func<ReceiverStatus, bool> Predicate { get; }

        public TaskCompletionSource<ReceiverStatus> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
