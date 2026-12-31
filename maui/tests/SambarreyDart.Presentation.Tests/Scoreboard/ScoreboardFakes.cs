using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

/// <summary>Une vraie base en mémoire, un ViewModel, et de quoi observer sons, télé et publications.</summary>
internal sealed class ScoreboardHarness
{
    public ScoreboardHarness()
    {
        Repository = new DartRepository(Database);
        ViewModel = NewViewModel();
    }

    /// <summary>Jamais fermée : une publication peut encore la lire quand le test se termine.</summary>
    public DartDatabase Database { get; } = DartDatabase.OpenInMemory();
    public DartRepository Repository { get; }
    public ScoreboardWriteQueue Queue { get; } = new();
    public RecordingAudio Audio { get; } = new();
    public RecordingCast Cast { get; } = new();
    public RecordingPublisher Publisher { get; } = new();
    public RecordingDialogs Dialogs { get; } = new();
    public FixedDevice Device { get; } = new();
    public ScoreboardViewModel ViewModel { get; }
    public long MatchId { get; private set; }
    public IReadOnlyList<long> PlayerIds { get; private set; } = [];

    public ScoreboardUiState State => ViewModel.State;

    public ScoreboardViewModel NewViewModel() => new(Repository, Audio, Cast, Publisher, Device, Dialogs, Queue);

    public async Task StartAsync(
        GameType type, int startingScore = 501, bool doubleOut = false, string[]? names = null, int[]? teams = null, int[]? targets = null)
    {
        var ids = new List<long>();
        foreach (var name in names ?? ["Camille", "Jules"]) ids.Add(await Repository.InsertPlayerAsync(name, "#FF43A047"));
        PlayerIds = ids;
        MatchId = await Repository.CreateMatchAsync(
            type, startingScore, doubleOut, ids, teams?.Select((team, i) => (ids[i], team)).ToDictionary(e => e.Item1, e => e.team));
        for (var i = 0; i < (targets?.Length ?? 0); i++)
        {
            await Repository.SetKillerTargetNumberAsync(MatchId, ids[i], targets![i]);
        }

        await ViewModel.LoadAsync(MatchId);
        Audio.Events.Clear();
        Cast.Sent.Clear();
    }

    /// <summary>Saisit des fléchettes d'affilée, sans attendre : « T20 D5 25 0 ».</summary>
    public void Throw(string darts)
    {
        foreach (var dart in darts.Split(' '))
        {
            var multiplier = dart[0] == 'T' ? 3 : dart[0] == 'D' ? 2 : 1;
            Assert.True(ViewModel.RegisterThrowAsync(int.Parse(dart.TrimStart('T', 'D')), multiplier).IsCompleted);
        }
    }

    public Task<IReadOnlyList<ThrowEntity>> StoredThrowsAsync() => Repository.GetMatchThrowsAsync(MatchId);

    /// <summary>Fait échouer toute insertion de cette valeur.</summary>
    public void FailInsertsOf(int baseValue) => Execute(
        $"CREATE TRIGGER fail_insert BEFORE INSERT ON throws WHEN NEW.baseValue = {baseValue} BEGIN SELECT RAISE(ABORT, 'panne'); END");

    public void Execute(string sql)
    {
        using var command = Database.Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition(), "Délai dépassé.");
    }
}

/// <summary>Exécute sur place ce que le thread d'affichage ferait à son tour, une chose après l'autre.</summary>
internal sealed class InlineContext : SynchronizationContext
{
    public override void Post(SendOrPostCallback callback, object? state) => callback(state);
}

internal sealed class RecordingAudio : IGameAudioController
{
    public List<GameSoundEvent> Events { get; } = [];
    public string VoiceStatus => "";
    public event EventHandler? VoiceStatusChanged { add { } remove { } }
    public void Handle(GameSoundEvent gameEvent) => Events.Add(gameEvent);
    public void UpdateSettings(GameAudioSettings settings) { }
    public void Play(GameSoundEvent gameEvent) { }
    public void Speak(Announcement announcement) { }
    public void SpeakNumber(int baseValue, int multiplier) { }
    public void SpeakTripleMiss() { }
    public void StopSpeaking() { }
    public void Dispose() { }
}

internal sealed class RecordingCast : ICastScoreboard
{
    public List<(ScoreboardUiState State, CastEvent? Event)> Sent { get; } = [];
    public int Releases { get; private set; }
    public CastConnectionState State { get; set; }
    public bool IsConnected => State == CastConnectionState.Connected;
    public string? DeviceName { get; set; }
    public string? LastError => null;
    public CastDevice? LastDevice { get; set; }
    public event Action? Changed { add { } remove { } }

    /// <summary>Télés signalées pendant la recherche, qui dure ensuite jusqu'à <see cref="SearchEnd"/>.</summary>
    public List<CastDevice> Devices { get; } = [];
    public TaskCompletionSource SearchEnd { get; } = new();
    public Func<CastDevice, CastConnectionState> Answer { get; set; } = _ => CastConnectionState.Connected;

    public async Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default)
    {
        foreach (var device in Devices) progress?.Report(device);
        await SearchEnd.Task;
        return Devices;
    }

    public Task<bool> ConnectAsync(CastDevice device)
    {
        DeviceName = device.Name;
        State = Answer(device);
        return Task.FromResult(IsConnected);
    }

    public Task DisconnectAsync()
    {
        State = CastConnectionState.Disconnected;
        return Task.CompletedTask;
    }

    public void Send(ScoreboardUiState state, CastEvent? gameEvent = null) => Sent.Add((state, gameEvent));
    public void Release() => Releases++;
}

internal sealed class RecordingPublisher : ILeaderboardPublisher
{
    public List<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Players, bool Force)> Published { get; } = [];

    public Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default)
    {
        lock (Published) Published.Add((players, force));
        return Task.FromResult(PublishResult.Failed("test"));
    }

    public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => Task.FromResult<RemoteLeaderboard?>(null);

    public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class RecordingDialogs : IDialogService
{
    public List<string> Toasts { get; } = [];
    public void Toast(string message) => Toasts.Add(message);
    public Task AlertAsync(string title, string message, string accept = "OK") => throw new NotSupportedException();

    public Task<bool> ConfirmAsync(
        string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false) =>
        throw new NotSupportedException();

    public Task<string?> PromptAsync(
        string title, string? message = null, string? initialValue = null, string? placeholder = null,
        string accept = "Valider", string cancel = "Annuler") => throw new NotSupportedException();

    public Task<int?> ChooseAsync(string title, IReadOnlyList<string> options, string cancel = "Annuler") =>
        throw new NotSupportedException();
}

internal sealed class FixedDevice : IDeviceInfoProvider
{
    public double SmallestScreenWidth { get; set; } = 768;
    public double ScreenWidth => SmallestScreenWidth;
    public event EventHandler? ScreenWidthChanged { add { } remove { } }
}
