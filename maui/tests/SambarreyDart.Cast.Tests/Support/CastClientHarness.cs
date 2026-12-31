using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.Cast.Tests.Support;

/// <summary>Un client aux délais raccourcis, avec le relevé de ses évènements.</summary>
internal sealed class CastClientHarness : IAsyncDisposable
{
    private readonly List<CastConnectionState> _states = new();
    private readonly List<CastReconnectedEventArgs> _reconnections = new();
    private readonly List<CastMessageReceivedEventArgs> _messages = new();

    public CastClientHarness(
        bool autoReconnect = true,
        bool relaunchOnReconnect = true,
        int heartbeatIntervalMs = 100,
        int heartbeatTimeoutMs = 5000,
        int namespaceReadyTimeoutMs = 300,
        int? giveUpAfterMs = null,
        int launchTimeoutMs = 3000,
        Func<Task>? beforeSend = null)
    {
        Client = new CastClient(new CastClientOptions
        {
            ConnectTimeout = TimeSpan.FromSeconds(2),
            RequestTimeout = TimeSpan.FromSeconds(1),
            LaunchTimeout = TimeSpan.FromMilliseconds(launchTimeoutMs),
            StopTimeout = TimeSpan.FromSeconds(1),
            HeartbeatInterval = TimeSpan.FromMilliseconds(heartbeatIntervalMs),
            HeartbeatTimeout = TimeSpan.FromMilliseconds(heartbeatTimeoutMs),
            NamespaceReadyTimeout = TimeSpan.FromMilliseconds(namespaceReadyTimeoutMs),
            AutoReconnect = autoReconnect,
            RelaunchOnReconnect = relaunchOnReconnect,
            ReconnectInitialDelay = TimeSpan.FromMilliseconds(40),
            ReconnectMaxDelay = TimeSpan.FromMilliseconds(120),
            ReconnectGiveUpAfter = giveUpAfterMs is { } ms ? TimeSpan.FromMilliseconds(ms) : null,
            BeforeSendHook = beforeSend,
        });

        Client.StateChanged += (_, args) =>
        {
            lock (_states) _states.Add(args.NewState);
        };
        Client.Reconnected += (_, args) =>
        {
            lock (_reconnections) _reconnections.Add(args);
        };
        Client.MessageReceived += (_, args) =>
        {
            lock (_messages) _messages.Add(args);
        };
    }

    public CastClient Client { get; }

    /// <summary>États successifs annoncés par <c>StateChanged</c>.</summary>
    public IReadOnlyList<CastConnectionState> States
    {
        get
        {
            lock (_states) return _states.ToArray();
        }
    }

    public IReadOnlyList<CastReconnectedEventArgs> Reconnections
    {
        get
        {
            lock (_reconnections) return _reconnections.ToArray();
        }
    }

    public IReadOnlyList<CastMessageReceivedEventArgs> Messages
    {
        get
        {
            lock (_messages) return _messages.ToArray();
        }
    }

    public Task<bool> ConnectAsync(FakeChromecast fake, CastLaunchPolicy policy = CastLaunchPolicy.LaunchOrJoin) =>
        Client.ConnectAsync(fake.Device, policy);

    public Task<CastSendResult> SendAsync(string json) => Client.SendAsync(CastDefaults.Namespace, json);

    public Task WaitForStateAsync(CastConnectionState state) =>
        Wait.UntilAsync(() => Client.State == state, $"état {state} (actuel : {Client.State})");

    public ValueTask DisposeAsync() => Client.DisposeAsync();
}
