using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Tests.Setup;

internal static class Eventually
{
    /// <summary>Attend l'effet d'une relecture lancée en arrière-plan.</summary>
    public static async Task True(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }
}

internal sealed class FakeDialogs : IDialogService
{
    public bool Answer { get; set; } = true;

    public Task AlertAsync(string title, string message, string accept = "OK") => Task.CompletedTask;

    public Task<bool> ConfirmAsync(
        string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false) =>
        Task.FromResult(Answer);

    public Task<string?> PromptAsync(
        string title, string? message = null, string? initialValue = null, string? placeholder = null,
        string accept = "Valider", string cancel = "Annuler") => Task.FromResult<string?>(null);

    public Task<int?> ChooseAsync(string title, IReadOnlyList<string> options, string cancel = "Annuler") =>
        Task.FromResult<int?>(null);

    public void Toast(string message)
    {
    }
}

internal sealed class FakeNavigation : INavigationService
{
    public List<(string Route, IReadOnlyDictionary<string, object>? Parameters)> Visits { get; } = [];

    public Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null)
    {
        Visits.Add((route, parameters));
        return Task.CompletedTask;
    }

    public Task GoBackAsync() => Task.CompletedTask;
}

internal sealed class FakeCast : ICastScoreboard
{
    public CastConnectionState State => CastConnectionState.Disconnected;
    public bool IsConnected { get; set; }
    public string? DeviceName => null;
    public string? LastError => null;
    public event Action? Changed { add { } remove { } }

    public Task<IReadOnlyList<CastDevice>> DiscoverAsync(
        IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CastDevice>>([]);

    public Task<bool> ConnectAsync(CastDevice device) => Task.FromResult(false);
    public Task DisconnectAsync() => Task.CompletedTask;

    public void Send(ScoreboardUiState state, CastEvent? gameEvent = null)
    {
    }

    public void Release()
    {
    }
}

internal sealed class FakeDevice(double smallest) : IDeviceInfoProvider
{
    public double SmallestScreenWidth => smallest;
    public double ScreenWidth => smallest;
    public event EventHandler? ScreenWidthChanged { add { } remove { } }
}

/// <summary>Rend les réponses données, dans l'ordre ; la dernière se répète. Refuse toute publication.</summary>
internal sealed class FakeLeaderboard(params FetchResult[] results) : ILeaderboardPublisher
{
    public int Fetches { get; private set; }

    public Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default) =>
        throw new InvalidOperationException("Cet écran ne publie jamais.");

    public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => throw new NotSupportedException();

    public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) =>
        Task.FromResult(results[Math.Min(Fetches++, results.Length - 1)]);
}
