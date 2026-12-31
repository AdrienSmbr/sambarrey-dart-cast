using System.Text.Json.Nodes;
using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Settings;
using static SambarreyDart.Presentation.Tests.Scoreboard.ScoreboardHarness;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

public sealed class CastScoreboardTests
{
    private static readonly CastDevice Salon = new("salon", "Télé du salon", "192.0.2.10");

    private readonly FakeCastClient _client = new();
    private readonly FakeDiscovery _discovery = new();
    private readonly AppPreferences _preferences = new(new InMemoryKeyValueStore());
    private readonly CastScoreboard _cast;
    private int _created;

    public CastScoreboardTests()
    {
        _cast = new CastScoreboard(
            () =>
            {
                _created++;
                return _client;
            },
            () =>
            {
                _created++;
                return _discovery;
            },
            _preferences);
    }

    private static ScoreboardUiState Turn(int turnIndex, bool isWon = false) => new()
    {
        GameType = GameType.X01_501,
        TurnIndex = turnIndex,
        X01Players = [new PlayerGameState(1, "Camille", "#FF43A047", 501)],
        ActivePlayerId = 1,
        Winner = isWon ? new PlayerEntity { Id = 1, Name = "Camille" } : null,
    };

    [Fact]
    public void Nothing_is_created_without_a_tv()
    {
        _cast.Send(Turn(1));
        _cast.Release();
        Assert.Equal(CastConnectionState.Disconnected, _cast.State);
        Assert.Null(_cast.DeviceName);
        Assert.Null(_cast.LastDevice);
        Assert.Equal(0, _created);
    }

    [Fact]
    public async Task Connecting_shows_the_current_match_and_remembers_the_tv()
    {
        _cast.Send(Turn(1));
        _cast.Send(Turn(2), new CastEvent.Eliminated("Jules"));

        Assert.True(await _cast.ConnectAsync(Salon));
        await WaitForAsync(() => _client.Messages.Count == 1);
        Assert.Equal(2, (int)_client.Messages[0]["turnIndex"]!);
        Assert.False(_client.Messages[0].ContainsKey("event"));
        Assert.Equal(Salon, _cast.LastDevice);
        Assert.Equal("Télé du salon", _cast.DeviceName);
    }

    [Fact]
    public async Task Coming_back_after_a_cut_resends_the_last_state()
    {
        await _cast.ConnectAsync(Salon);
        await WaitForAsync(() => _client.Messages.Count == 1);
        Assert.Equal("reset", (string)_client.Messages[0]["type"]!);

        _client.SetState(CastConnectionState.Connecting);
        _cast.Send(Turn(5));
        _client.SetState(CastConnectionState.Connected);
        await WaitForAsync(() => _client.Messages.Count == 2);
        Assert.Equal(5, (int)_client.Messages[1]["turnIndex"]!);
    }

    [Fact]
    public async Task A_slow_tv_skips_states_but_never_an_animation()
    {
        await _cast.ConnectAsync(Salon);
        await WaitForAsync(() => _client.Messages.Count == 1);
        _client.Gate = new TaskCompletionSource();

        _cast.Send(Turn(1));
        await WaitForAsync(() => _client.Messages.Count == 2);
        _cast.Send(Turn(2), new CastEvent.Eliminated("Jules"));
        _cast.Send(Turn(3));
        _client.Release();
        await WaitForAsync(() => _client.Messages.Count == 3);

        Assert.Equal(3, (int)_client.Messages[2]["turnIndex"]!);
        Assert.Equal("eliminated", (string)_client.Messages[2]["event"]!["kind"]!);
    }

    [Fact]
    public async Task An_undone_victory_is_not_celebrated()
    {
        await _cast.ConnectAsync(Salon);
        await WaitForAsync(() => _client.Messages.Count == 1);
        _client.Gate = new TaskCompletionSource();

        _cast.Send(Turn(1));
        await WaitForAsync(() => _client.Messages.Count == 2);
        _cast.Send(Turn(2, isWon: true), new CastEvent.Victory("Camille"));
        _cast.Send(Turn(2));
        _client.Release();
        await WaitForAsync(() => _client.Messages.Count == 3);
        Assert.False(_client.Messages[2].ContainsKey("event"));
    }

    [Fact]
    public async Task Releasing_puts_the_tv_back_to_its_waiting_screen()
    {
        await _cast.ConnectAsync(Salon);
        _cast.Send(Turn(1));
        _cast.Release();
        _cast.Release();
        await WaitForAsync(() => _client.Messages.Count > 0 && (string)_client.Messages[^1]["type"]! == "reset");
    }

    [Fact]
    public async Task A_tv_that_moved_is_found_again_by_its_identifier()
    {
        var moved = Salon with { Host = "192.0.2.99" };
        _client.Accepts = device => device.Host == moved.Host;
        _discovery.Devices.Add(moved);
        var states = new List<CastConnectionState>();
        _cast.Changed += () => states.Add(_cast.State);

        Assert.True(await _cast.ConnectAsync(Salon));
        Assert.Equal(moved, _cast.LastDevice);
        Assert.DoesNotContain(CastConnectionState.Error, states);
    }

    [Fact]
    public async Task A_failure_is_reported_and_not_remembered()
    {
        _client.Accepts = _ => false;
        Assert.False(await _cast.ConnectAsync(Salon));
        Assert.Equal(CastConnectionState.Error, _cast.State);
        Assert.Null(_preferences.LastCastDevice);
    }

    [Fact]
    public async Task Discovery_problems_give_an_empty_list()
    {
        _discovery.Fails = true;
        Assert.Empty(await _cast.DiscoverAsync());
    }

    [Fact]
    public async Task Relaunching_the_app_rejoins_the_tv_without_ever_starting_it()
    {
        await _cast.RejoinAsync();
        Assert.Equal(0, _created);

        _preferences.LastCastDevice = Salon.Serialize();
        await _cast.RejoinAsync();
        Assert.True(_cast.IsConnected);
        Assert.Equal(CastLaunchPolicy.JoinOnly, _client.Policy);
    }

    [Fact]
    public async Task A_tv_that_moved_on_is_left_alone_without_an_error()
    {
        _preferences.LastCastDevice = Salon.Serialize();
        _client.Accepts = _ => false;

        await _cast.RejoinAsync();

        Assert.Equal(CastConnectionState.Disconnected, _cast.State);
        Assert.Equal(Salon, _cast.LastDevice);
    }

    private sealed class FakeDiscovery : ICastDeviceDiscovery
    {
        public List<CastDevice> Devices { get; } = [];
        public bool Fails { get; set; }

        public Task<IReadOnlyList<CastDevice>> DiscoverAsync(
            TimeSpan duration, IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default) =>
            Fails ? throw new InvalidOperationException() : Task.FromResult<IReadOnlyList<CastDevice>>(Devices);
    }

    private sealed class FakeCastClient : ICastClient
    {
        private readonly List<JsonObject> _messages = [];

        public List<JsonObject> Messages
        {
            get
            {
                lock (_messages) return [.. _messages];
            }
        }

        public Func<CastDevice, bool> Accepts { get; set; } = _ => true;
        public TaskCompletionSource? Gate { get; set; }
        public CastConnectionState State { get; private set; }
        public bool IsConnected => State == CastConnectionState.Connected;
        public CastDevice? Device { get; private set; }
        public CastLaunchPolicy? Policy { get; private set; }
        public string? LastError => null;
        public event EventHandler<CastConnectionStateChangedEventArgs>? StateChanged;
        public event EventHandler<CastReconnectedEventArgs>? Reconnected { add { } remove { } }
        public event EventHandler<CastMessageReceivedEventArgs>? MessageReceived { add { } remove { } }

        public Task<bool> ConnectAsync(
            CastDevice device, CastLaunchPolicy policy = CastLaunchPolicy.LaunchOrJoin, CancellationToken cancellationToken = default)
        {
            (Device, Policy) = (device, policy);
            SetState(CastConnectionState.Connecting);
            SetState(Accepts(device) ? CastConnectionState.Connected : CastConnectionState.Error);
            return Task.FromResult(IsConnected);
        }

        public async Task<CastSendResult> SendAsync(string @namespace, string json, CancellationToken cancellationToken = default)
        {
            Assert.Equal(CastDefaults.Namespace, @namespace);
            lock (_messages) _messages.Add(JsonNode.Parse(json)!.AsObject());
            if (Gate is { } gate) await gate.Task;
            return CastSendResult.Sent;
        }

        public Task DisconnectAsync(bool stopReceiver = true, CancellationToken cancellationToken = default)
        {
            SetState(CastConnectionState.Disconnected);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Release()
        {
            var gate = Gate;
            Gate = null;
            gate!.SetResult();
        }

        public void SetState(CastConnectionState state)
        {
            var old = State;
            State = state;
            StateChanged?.Invoke(this, new CastConnectionStateChangedEventArgs(old, state, null));
        }
    }
}
