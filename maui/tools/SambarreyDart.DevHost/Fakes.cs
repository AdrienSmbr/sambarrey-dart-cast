using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.DevHost;

internal sealed class SilentSoundPlayer : ISoundPlayer
{
    public bool HasClip(string name) => false;

    public Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void StopAll()
    {
    }
}

internal sealed class SilentSpeech : ISpeechSynthesizer
{
    public string VoiceStatus => "Voix de démonstration (muette)";

    public event EventHandler? VoiceStatusChanged { add { } remove { } }

    public Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void Stop()
    {
    }
}

internal sealed class FixedDevice(double smallest) : IDeviceInfoProvider
{
    public double SmallestScreenWidth => smallest;

    public double ScreenWidth => smallest < 600 ? smallest : 1024;

    public event EventHandler? ScreenWidthChanged { add { } remove { } }
}

internal sealed class TempFileExchange : IFileExchange
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "sambarrey-devhost");

    public async Task<bool> ShareAsync(string fileName, Func<Stream, Task> write)
    {
        Directory.CreateDirectory(Folder);
        await using var stream = File.Create(Path.Combine(Folder, fileName));
        await write(stream);
        return true;
    }

    /// <summary>Rend le dernier fichier exporté.</summary>
    public Task<PickedFile?> PickAsync()
    {
        var file = Directory.Exists(Folder)
            ? new DirectoryInfo(Folder).GetFiles().OrderByDescending(info => info.LastWriteTimeUtc).FirstOrDefault()
            : null;
        return Task.FromResult(file is null ? null : new PickedFile(file.Name, file.FullName));
    }
}

/// <summary>Un classement en ligne fictif, plus riche que la base : rien n'est jamais publié.</summary>
internal sealed class DemoLeaderboard : ILeaderboardPublisher
{
    private static readonly RemoteLeaderboard Remote = new(
        new DateTimeOffset(2026, 9, 5, 20, 0, 0, TimeSpan.Zero),
        DemoData.Names.Select((name, index) => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["name"] = name,
            ["avatarColorHex"] = DemoData.Colors[index],
            ["totalWins"] = (long)(20 - index),
            ["gamesPlayed"] = (long)(60 - index * 2),
            ["podiumPoints"] = (long)(70 - index * 4),
            ["secondPlaces"] = (long)(8 - index / 2),
            ["thirdPlaces"] = 3L,
            ["x01PPR"] = 48.5 - index * 2,
        }).ToList());

    public Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default) =>
        Task.FromResult(PublishResult.SkippedRemoteIsRicher(LeaderboardTotals.GamesPlayed(players), Remote.TotalGamesPlayed));

    public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => Task.FromResult<RemoteLeaderboard?>(Remote);

    public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) =>
        Task.FromResult(new FetchResult(FetchStatus.Found, Remote));
}

/// <summary>Une télé toujours connectée, qui n'affiche rien.</summary>
internal sealed class ConnectedTv : ICastScoreboard
{
    public CastConnectionState State => CastConnectionState.Connected;
    public bool IsConnected => true;
    public string? DeviceName => "Télé du salon";
    public string? LastError => null;
    public event Action? Changed { add { } remove { } }

    public Task<IReadOnlyList<CastDevice>> DiscoverAsync(IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CastDevice>>([]);

    public Task<bool> ConnectAsync(CastDevice device) => Task.FromResult(true);
    public Task DisconnectAsync() => Task.CompletedTask;
    public void Send(ScoreboardUiState state, CastEvent? gameEvent = null) { }
    public void Release() { }
}
