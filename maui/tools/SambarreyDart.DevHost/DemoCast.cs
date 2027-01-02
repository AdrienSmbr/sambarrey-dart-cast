using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.DevHost;

/// <summary>Deux télés fictives, trouvées l'une après l'autre.</summary>
internal sealed class DemoDiscovery : ICastDeviceDiscovery
{
    private static readonly CastDevice[] Devices =
        [new("salon", "Télé du salon", "192.0.2.10", Model: "Chromecast"), new("garage", "Garage", "192.0.2.11", Model: "Google TV Streamer")];

    public async Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        TimeSpan duration, IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default)
    {
        foreach (var device in Devices)
        {
            await Task.Delay(400, CancellationToken.None);
            progress?.Report(device);
        }

        return Devices;
    }
}

/// <summary>Une télé qui accepte tout, sauf « Garage » et les adresses saisies à la main.</summary>
internal sealed class DemoCastClient : ICastClient
{
    public CastConnectionState State { get; private set; }

    public bool IsConnected => State == CastConnectionState.Connected;

    public CastDevice? Device { get; private set; }

    public string? LastError { get; private set; }

    public event EventHandler<CastConnectionStateChangedEventArgs>? StateChanged;

    public event EventHandler<CastReconnectedEventArgs>? Reconnected { add { } remove { } }

    public event EventHandler<CastMessageReceivedEventArgs>? MessageReceived { add { } remove { } }

    public async Task<bool> ConnectAsync(
        CastDevice device, CastLaunchPolicy policy = CastLaunchPolicy.LaunchOrJoin, CancellationToken cancellationToken = default)
    {
        Device = device;
        SetState(CastConnectionState.Connecting);
        await Task.Delay(800, CancellationToken.None);
        SetState(device.Id == "salon" ? CastConnectionState.Connected : CastConnectionState.Error, "Appareil injoignable.");
        return IsConnected;
    }

    public Task<CastSendResult> SendAsync(string @namespace, string json, CancellationToken cancellationToken = default) =>
        Task.FromResult(IsConnected ? CastSendResult.Sent : CastSendResult.NotConnected);

    public Task DisconnectAsync(bool stopReceiver = true, CancellationToken cancellationToken = default)
    {
        SetState(CastConnectionState.Disconnected);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private void SetState(CastConnectionState state, string? error = null)
    {
        var old = State;
        (State, LastError) = (state, state == CastConnectionState.Error ? error : null);
        StateChanged?.Invoke(this, new CastConnectionStateChangedEventArgs(old, state, LastError));
    }
}
