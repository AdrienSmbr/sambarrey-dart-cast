using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// Affiche la partie sur la télé.
///
/// Le client n'est créé qu'à la première connexion demandée : sans télé, rien ne tourne. Les
/// messages sont fabriqués et envoyés un par un hors du thread d'affichage ; quand le réseau ne suit
/// pas, seul le dernier état part, avec l'animation qu'un état sauté aurait emportée.
/// </summary>
public sealed class CastScoreboard(
    Func<ICastClient> createClient, Func<ICastDeviceDiscovery> createDiscovery, IAppPreferences preferences)
    : ICastScoreboard
{
    private static readonly TimeSpan SearchDuration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan RelocationDuration = TimeSpan.FromSeconds(4);

    /// <param name="State">L'état à afficher ; null pour l'écran d'attente.</param>
    private sealed record Outgoing(ScoreboardUiState? State, CastEvent? Event);

    private readonly object _gate = new();
    private readonly Lazy<ICastDeviceDiscovery> _discovery = new(createDiscovery);

    private ICastClient? _client;
    private ScoreboardUiState? _lastState;
    private Outgoing? _pending;
    private bool _isSending;

    /// <summary>Connexion demandée en cours ; 0 si aucune. Une demande plus récente remplace l'ancienne.</summary>
    private int _attempt;
    private int _lastAttempt;

    public event Action? Changed;

    public CastConnectionState State
    {
        get
        {
            ICastClient? client;
            bool isConnecting;
            lock (_gate) (client, isConnecting) = (_client, _attempt != 0);

            var state = client?.State ?? CastConnectionState.Disconnected;
            // La télé peut avoir changé d'adresse : tant qu'on la cherche, l'échec n'est pas encore une erreur.
            return isConnecting && state != CastConnectionState.Connected ? CastConnectionState.Connecting : state;
        }
    }

    public bool IsConnected => State == CastConnectionState.Connected;

    public string? DeviceName => CurrentClient?.Device?.Name;

    public CastDevice? LastDevice =>
        CastDevice.TryDeserialize(preferences.LastCastDevice, out var device) ? device : null;

    private ICastClient? CurrentClient
    {
        get
        {
            lock (_gate) return _client;
        }
    }

    public async Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _discovery.Value.DiscoverAsync(SearchDuration, progress, cancellationToken);
        }
        catch (Exception)
        {
            return [];
        }
    }

    public Task<bool> ConnectAsync(CastDevice device) => ConnectAsync(device, CastLaunchPolicy.LaunchOrJoin);

    public async Task RejoinAsync()
    {
        if (LastDevice is not { } device || State != CastConnectionState.Disconnected) return;
        await ConnectAsync(device, CastLaunchPolicy.JoinOnly);
    }

    private async Task<bool> ConnectAsync(CastDevice device, CastLaunchPolicy policy)
    {
        int attempt;
        lock (_gate) attempt = _attempt = ++_lastAttempt;
        var isConnected = false;
        try
        {
            var client = GetClient();
            RaiseChanged();

            isConnected = await client.ConnectAsync(device, policy);
            if (!isConnected && !device.IsManual && IsCurrent(attempt))
            {
                // L'adresse change au gré de la box, pas l'identifiant.
                var moved = await _discovery.Value.FindByIdAsync(device.Id, RelocationDuration);
                if (moved is not null && IsCurrent(attempt) && (moved.Host != device.Host || moved.Port != device.Port))
                {
                    device = moved;
                    isConnected = await client.ConnectAsync(device, policy);
                }
            }

            if (isConnected) preferences.LastCastDevice = device.Serialize();
            // Personne n'a rien demandé : la reprise manquée n'est pas une erreur à montrer.
            else if (policy == CastLaunchPolicy.JoinOnly && IsCurrent(attempt)) await client.DisconnectAsync(stopReceiver: false);
        }
        catch (Exception)
        {
            // Sans télé, la partie se joue sur l'appareil.
        }
        finally
        {
            lock (_gate)
            {
                if (_attempt == attempt) _attempt = 0;
            }

            RaiseChanged();
        }

        return isConnected;
    }

    public async Task DisconnectAsync()
    {
        ICastClient? client;
        lock (_gate) (client, _attempt) = (_client, 0);
        try
        {
            if (client is not null) await client.DisconnectAsync();
        }
        catch (Exception)
        {
            // Rien à couper.
        }

        RaiseChanged();
    }

    public void Send(ScoreboardUiState state, CastEvent? gameEvent = null)
    {
        lock (_gate)
        {
            _lastState = state;
            Post(new Outgoing(state, gameEvent));
        }
    }

    public void Release()
    {
        lock (_gate)
        {
            if (_lastState is null) return;
            _lastState = null;
            Post(new Outgoing(null, null));
        }
    }

    private bool IsCurrent(int attempt)
    {
        lock (_gate) return _attempt == attempt;
    }

    private ICastClient GetClient()
    {
        lock (_gate)
        {
            if (_client is not null) return _client;
            _client = createClient();
            _client.StateChanged += OnStateChanged;
            return _client;
        }
    }

    private void OnStateChanged(object? sender, CastConnectionStateChangedEventArgs args)
    {
        if (args.NewState == CastConnectionState.Connected)
        {
            // La télé arrive, ou revient, en cours de route. Sans partie, on efface celle qu'elle
            // afficherait encore d'une session précédente.
            lock (_gate) Post(new Outgoing(_lastState, null));
        }

        RaiseChanged();
    }

    /// <summary>Remplace le message en attente et lance l'envoi au besoin. À appeler sous le verrou.</summary>
    private void Post(Outgoing message)
    {
        if (_client is not { IsConnected: true })
        {
            _pending = null;
            return;
        }

        var skipped = _pending?.Event;
        var isObsolete = skipped is CastEvent.Victory && message.State?.Winner is null;
        _pending = message.State is not null && message.Event is null && !isObsolete
            ? message with { Event = skipped }
            : message;

        if (_isSending) return;
        _isSending = true;
        _ = Task.Run(SendPendingAsync);
    }

    private async Task SendPendingAsync()
    {
        while (true)
        {
            Outgoing message;
            ICastClient client;
            lock (_gate)
            {
                if (_pending is null || _client is null)
                {
                    _isSending = false;
                    return;
                }

                (message, client, _pending) = (_pending, _client, null);
            }

            try
            {
                var json = message.State is null ? CastPayload.Reset : CastPayload.State(message.State, message.Event);
                await client.SendAsync(CastDefaults.Namespace, json).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Le prochain état remettra la télé d'aplomb.
            }
        }
    }

    private void RaiseChanged() => Changed?.Invoke();
}
