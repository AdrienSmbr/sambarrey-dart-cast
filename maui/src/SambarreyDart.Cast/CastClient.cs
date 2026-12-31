using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Protocol;
using SambarreyDart.Cast.Transport;

namespace SambarreyDart.Cast;

/// <summary>
/// Client Cast v2 : ouvre la liaison avec un Chromecast, lance ou rejoint la page
/// receiver, y envoie des messages JSON, et rétablit la liaison tout seul après une
/// coupure réseau.
///
/// Écrit en C# pur parce que le SDK Cast d'iOS exige iOS 13 et que l'iPad visé
/// tourne sous iOS 12 : le même code sert sur Android et iOS.
///
/// Volontairement tolérant : aucune méthode publique ne lève d'exception, et un
/// gestionnaire d'évènement qui en lève une ne casse rien.
/// </summary>
public sealed class CastClient : ICastClient
{
    private readonly CastClientOptions _options;
    private readonly object _sync = new();

    /// <summary>Une seule connexion ou déconnexion à la fois.</summary>
    private readonly SemaphoreSlim _lifecycle = new(1, 1);

    private readonly SerialNotifier _notifier = new();
    private readonly PendingSendQueue _queue = new();
    private readonly CancellationTokenSource _disposal = new();
    private readonly Task _pump;

    private CastConnectionState _state = CastConnectionState.Disconnected;
    private CastDevice? _device;
    private CastSession? _session;
    private string? _lastError;

    /// <summary>Annule la connexion ou la reconnexion en cours quand l'intention change.</summary>
    private CancellationTokenSource? _intent;

    /// <summary>
    /// Numéro de l'intention courante, incrémenté à chaque connexion ou déconnexion
    /// demandée. Une opération lancée sous un ancien numéro ne touche plus à rien.
    /// </summary>
    private int _epoch;

    private int _disposed;

    public CastClient()
        : this(new CastClientOptions())
    {
    }

    public CastClient(CastClientOptions options)
    {
        _options = options ?? new CastClientOptions();
        _pump = Task.Run(PumpAsync);
    }

    /// <inheritdoc />
    public event EventHandler<CastConnectionStateChangedEventArgs>? StateChanged;

    /// <inheritdoc />
    public event EventHandler<CastReconnectedEventArgs>? Reconnected;

    /// <inheritdoc />
    public event EventHandler<CastMessageReceivedEventArgs>? MessageReceived;

    /// <inheritdoc />
    public CastConnectionState State
    {
        get
        {
            lock (_sync) return _state;
        }
    }

    /// <inheritdoc />
    public bool IsConnected => State == CastConnectionState.Connected;

    /// <inheritdoc />
    public CastDevice? Device
    {
        get
        {
            lock (_sync) return _device;
        }
    }

    /// <inheritdoc />
    public string? LastError
    {
        get
        {
            lock (_sync) return _lastError;
        }
    }

    private bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <inheritdoc />
    public async Task<bool> ConnectAsync(
        CastDevice device,
        CastLaunchPolicy policy = CastLaunchPolicy.LaunchOrJoin,
        CancellationToken cancellationToken = default)
    {
        if (device is null || IsDisposed) return false;

        try
        {
            int epoch;
            CancellationTokenSource intent;
            CancellationTokenSource? previousIntent;
            CastSession? previousSession;
            lock (_sync)
            {
                // Déjà relié à cet appareil : rien à refaire, et surtout pas de
                // rechargement de la page.
                if (_session is { IsEnded: false } current
                    && _state == CastConnectionState.Connected
                    && SameEndpoint(current.Device, device))
                {
                    return true;
                }

                epoch = ++_epoch;
                previousIntent = _intent;
                intent = _intent = new CancellationTokenSource();
                previousSession = _session;
                _session = null;
                _device = device;
            }

            Cancel(previousIntent);

            await _lifecycle.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (previousSession is not null)
                {
                    // On change de télé : l'ancienne ne doit pas garder un score figé.
                    // Même télé : on va rejoindre la page, inutile de l'arrêter.
                    var stop = !SameEndpoint(previousSession.Device, device);
                    await previousSession.CloseAsync(stop, CancellationToken.None).ConfigureAwait(false);
                }

                if (!SetState(epoch, CastConnectionState.Connecting)) return false;

                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, intent.Token);
                var attempt = await TryEstablishAsync(device, policy, linked.Token).ConfigureAwait(false);
                switch (attempt.Outcome)
                {
                    case EstablishOutcome.Success:
                        return Commit(attempt.Session!, epoch, reconnected: false);

                    case EstablishOutcome.ApplicationNotRunning:
                    case EstablishOutcome.Cancelled:
                        SetState(epoch, CastConnectionState.Disconnected);
                        return false;

                    default:
                        SetState(epoch, CastConnectionState.Error, attempt.Error);
                        return false;
                }
            }
            finally
            {
                _lifecycle.Release();
            }
        }
        catch (Exception exception)
        {
            Log($"Connexion Cast en échec : {exception.Message}");
            return false;
        }
    }

    /// <inheritdoc />
    public Task<CastSendResult> SendAsync(string @namespace, string json, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrEmpty(@namespace) || json is null || IsDisposed)
            {
                return Task.FromResult(CastSendResult.Failed);
            }

            if (cancellationToken.IsCancellationRequested) return Task.FromResult(CastSendResult.Cancelled);

            // Sans télé branchée, le cas de loin le plus fréquent, on s'arrête ici.
            CastSession? session;
            lock (_sync) session = _state == CastConnectionState.Connected ? _session : null;
            if (session is null) return Task.FromResult(CastSendResult.NotConnected);

            var probe = CastMessage.Text(CastNamespaces.SenderId, session.TransportId, @namespace, json);
            if (CastMessageCodec.GetEncodedSize(probe) > CastFraming.MaxBodySize)
            {
                return Task.FromResult(CastSendResult.TooLarge);
            }

            var (item, superseded) = _queue.Enqueue(@namespace, json);
            superseded?.Complete(CastSendResult.Superseded);
            return cancellationToken.CanBeCanceled ? AwaitSendAsync(item, cancellationToken) : item.Task;
        }
        catch (Exception exception)
        {
            Log($"Envoi Cast en échec : {exception.Message}");
            return Task.FromResult(CastSendResult.Failed);
        }
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(bool stopReceiver = true, CancellationToken cancellationToken = default)
    {
        try
        {
            int epoch;
            CancellationTokenSource? previousIntent;
            CastSession? session;
            lock (_sync)
            {
                epoch = ++_epoch;
                previousIntent = _intent;
                _intent = null;
                session = _session;
                _session = null;
            }

            Cancel(previousIntent);

            await _lifecycle.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (session is not null) await session.CloseAsync(stopReceiver, cancellationToken).ConfigureAwait(false);
                SetState(epoch, CastConnectionState.Disconnected);
            }
            finally
            {
                _lifecycle.Release();
            }
        }
        catch (Exception exception)
        {
            Log($"Déconnexion Cast en échec : {exception.Message}");
        }
    }

    /// <summary>
    /// Libère le client. La page receiver n'est pas arrêtée : fermer l'app en pleine
    /// partie ne doit pas couper la télé, on la retrouvera au retour.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        await DisconnectAsync(stopReceiver: false).ConfigureAwait(false);
        Cancel(_disposal);
        try
        {
            await _pump.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // La pompe ne lève rien ; par prudence on n'en laisse rien sortir.
        }
    }

    private static bool SameEndpoint(CastDevice? left, CastDevice? right) =>
        left is not null
        && right is not null
        && left.Port == right.Port
        && string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase);

    private static void Cancel(CancellationTokenSource? source)
    {
        try
        {
            source?.Cancel();
        }
        catch (Exception)
        {
            // Un abonné à l'annulation qui lève une exception ne doit rien casser ici.
        }
    }

    private static async Task<CastSendResult> AwaitSendAsync(PendingSend item, CancellationToken cancellationToken)
    {
        try
        {
            return await item.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CastSendResult.Cancelled;
        }
    }

    private async Task<EstablishAttempt> TryEstablishAsync(
        CastDevice device,
        CastLaunchPolicy policy,
        CancellationToken cancellationToken)
    {
        try
        {
            var session = await CastSession
                .EstablishAsync(device, _options, policy, OnSessionEnded, OnApplicationMessage, cancellationToken)
                .ConfigureAwait(false);
            return new EstablishAttempt(EstablishOutcome.Success, session, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EstablishAttempt(EstablishOutcome.Cancelled, null, null);
        }
        catch (CastConnectException exception) when (exception.Failure == CastConnectFailure.ApplicationNotRunning)
        {
            return new EstablishAttempt(EstablishOutcome.ApplicationNotRunning, null, exception.Message);
        }
        catch (Exception exception)
        {
            Log($"Ouverture de session Cast en échec : {exception.Message}");
            return new EstablishAttempt(EstablishOutcome.Failed, null, exception.Message);
        }
    }

    /// <summary>Adopte une session fraîchement ouverte, sauf si l'intention a changé entre-temps.</summary>
    private bool Commit(CastSession session, int epoch, bool reconnected)
    {
        bool adopted;
        lock (_sync)
        {
            adopted = epoch == _epoch;
            if (adopted)
            {
                _session = session;
                SetStateLocked(CastConnectionState.Connected, null);
                if (reconnected)
                {
                    var args = new CastReconnectedEventArgs(session.Launched);
                    _notifier.Enqueue(() => Raise(Reconnected, args));
                }
            }
        }

        if (!adopted)
        {
            // Plus personne n'en veut. Si on vient de lancer la page pour rien, on l'éteint.
            _ = session.CloseAsync(session.Launched, CancellationToken.None);
            return false;
        }

        _notifier.Drain();

        // La session a pu tomber entre son ouverture et son adoption, quand sa fin
        // n'intéressait encore personne.
        if (session.IsEnded) OnSessionEnded(session, session.EndReason);
        return true;
    }

    private void OnSessionEnded(CastSession session, CastSessionEndReason reason)
    {
        try
        {
            var reconnect = false;
            int epoch;
            CastDevice? device;
            CancellationTokenSource? intent;
            lock (_sync)
            {
                if (!ReferenceEquals(_session, session)) return;
                _session = null;
                epoch = _epoch;
                device = _device;
                intent = _intent;

                if (reason == CastSessionEndReason.ApplicationClosed)
                {
                    // Quelqu'un a pris la télé pour autre chose : on ne la lui reprend pas.
                    SetStateLocked(CastConnectionState.Disconnected, "La télé a fermé l'écran distant.");
                }
                else if (_options.AutoReconnect && device is not null && intent is not null && !IsDisposed)
                {
                    SetStateLocked(CastConnectionState.Connecting, null);
                    reconnect = true;
                }
                else
                {
                    SetStateLocked(CastConnectionState.Error, "Connexion à la télé perdue.");
                }
            }

            _notifier.Drain();
            if (reconnect)
            {
                var token = intent!.Token;
                _ = Task.Run(() => ReconnectLoopAsync(device!, epoch, token), CancellationToken.None);
            }
        }
        catch (Exception exception)
        {
            Log($"Traitement d'une fin de session en échec : {exception.Message}");
        }
    }

    /// <summary>
    /// Retente la connexion jusqu'à y arriver, en espaçant les essais. S'arrête dès
    /// que l'intention change (déconnexion ou nouvelle connexion demandée).
    /// </summary>
    private async Task ReconnectLoopAsync(CastDevice device, int epoch, CancellationToken cancellationToken)
    {
        try
        {
            var policy = _options.RelaunchOnReconnect ? CastLaunchPolicy.LaunchOrJoin : CastLaunchPolicy.JoinOnly;
            var startedAt = Environment.TickCount64;
            var delay = _options.ReconnectInitialDelay;
            string? lastError = null;

            while (!cancellationToken.IsCancellationRequested)
            {
                if (_options.ReconnectGiveUpAfter is { } limit
                    && Environment.TickCount64 - startedAt > limit.TotalMilliseconds)
                {
                    SetState(epoch, CastConnectionState.Error, lastError ?? "Connexion à la télé perdue.");
                    return;
                }

                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);

                var attempt = await TryEstablishAsync(device, policy, cancellationToken).ConfigureAwait(false);
                switch (attempt.Outcome)
                {
                    case EstablishOutcome.Success:
                        Commit(attempt.Session!, epoch, reconnected: true);
                        return;

                    case EstablishOutcome.ApplicationNotRunning:
                        SetState(epoch, CastConnectionState.Disconnected, attempt.Error);
                        return;

                    case EstablishOutcome.Cancelled:
                        return;
                }

                lastError = attempt.Error;
                var doubled = TimeSpan.FromTicks(delay.Ticks * 2);
                delay = doubled < _options.ReconnectMaxDelay ? doubled : _options.ReconnectMaxDelay;
            }
        }
        catch (OperationCanceledException)
        {
            // Déconnexion demandée pendant l'attente.
        }
        catch (Exception exception)
        {
            Log($"Reconnexion Cast interrompue : {exception.Message}");
            SetState(epoch, CastConnectionState.Error, exception.Message);
        }
    }

    private void OnApplicationMessage(string @namespace, string payload)
    {
        var args = new CastMessageReceivedEventArgs(@namespace, payload);
        _notifier.Enqueue(() => Raise(MessageReceived, args));
        _notifier.Drain();
    }

    /// <summary>
    /// Envoie les messages un par un. Une seule pompe et pas d'envois parallèles :
    /// les messages doivent arriver à la télé dans l'ordre où la partie les a
    /// produits, sinon un état plus ancien pourrait écraser le plus récent.
    /// </summary>
    private async Task PumpAsync()
    {
        while (true)
        {
            try
            {
                await _queue.WaitAsync(_disposal.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            while (_queue.TryTake(out var item))
            {
                CastSendResult result;
                try
                {
                    if (_options.BeforeSendHook is { } hook) await hook().ConfigureAwait(false);

                    CastSession? session;
                    lock (_sync) session = _session;
                    if (session is null)
                    {
                        result = CastSendResult.NotConnected;
                    }
                    else
                    {
                        var sent = await session.SendApplicationMessageAsync(item.Namespace, item.Json)
                            .ConfigureAwait(false);
                        result = sent ? CastSendResult.Sent : CastSendResult.Failed;
                    }
                }
                catch (Exception exception)
                {
                    Log($"Envoi Cast en échec : {exception.Message}");
                    result = CastSendResult.Failed;
                }

                item.Complete(result);
            }
        }

        while (_queue.TryTake(out var abandoned)) abandoned.Complete(CastSendResult.NotConnected);
    }

    private bool SetState(int epoch, CastConnectionState state, string? error = null)
    {
        lock (_sync)
        {
            if (epoch != _epoch) return false;
            SetStateLocked(state, error);
        }

        _notifier.Drain();
        return true;
    }

    private void SetStateLocked(CastConnectionState state, string? error)
    {
        var healthy = state is CastConnectionState.Connected or CastConnectionState.Connecting;
        _lastError = healthy ? null : error;

        var old = _state;
        if (old == state) return;
        _state = state;

        var args = new CastConnectionStateChangedEventArgs(old, state, _lastError);
        _notifier.Enqueue(() => Raise(StateChanged, args));
    }

    /// <summary>Lève un évènement abonné par abonné : celui qui plante n'empêche pas les autres d'être prévenus.</summary>
    private void Raise<TArgs>(EventHandler<TArgs>? handlers, TArgs args)
    {
        if (handlers is null) return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((EventHandler<TArgs>)handler).Invoke(this, args);
            }
            catch (Exception exception)
            {
                Log($"Un abonné Cast a levé une exception : {exception.Message}");
            }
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

    private enum EstablishOutcome
    {
        Success,
        ApplicationNotRunning,
        Cancelled,
        Failed,
    }

    private readonly record struct EstablishAttempt(EstablishOutcome Outcome, CastSession? Session, string? Error);

    /// <summary>
    /// Lève les évènements un par un, dans l'ordre où ils ont été déposés, et hors de
    /// tout verrou : un abonné peut rappeler le client sans risque d'interblocage.
    /// </summary>
    private sealed class SerialNotifier
    {
        private readonly Queue<Action> _pending = new();
        private bool _draining;

        public void Enqueue(Action notification)
        {
            lock (_pending) _pending.Enqueue(notification);
        }

        public void Drain()
        {
            while (true)
            {
                Action notification;
                lock (_pending)
                {
                    if (_draining || _pending.Count == 0) return;
                    _draining = true;
                    notification = _pending.Dequeue();
                }

                try
                {
                    notification();
                }
                catch (Exception)
                {
                    // Raise avale déjà les exceptions des abonnés.
                }
                finally
                {
                    lock (_pending) _draining = false;
                }
            }
        }
    }
}
