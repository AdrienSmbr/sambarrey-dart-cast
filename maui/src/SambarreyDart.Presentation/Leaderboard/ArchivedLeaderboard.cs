using SambarreyDart.Cloud.Leaderboard;

namespace SambarreyDart.Presentation.Leaderboard;

/// <summary>Un joueur de l'ancien classement en ligne.</summary>
public sealed record ArchivedPlayer(
    string Name, string ColorHex, long Wins, long Games, long Seconds, long Thirds, long PodiumPoints, double? X01Ppr);

/// <summary>Le classement publié en ligne par l'ancienne tablette, gardé à part des parties de cet appareil.</summary>
public sealed class ArchivedLeaderboard
{
    private bool _superseded;

    public event Action? Changed;

    public IReadOnlyList<ArchivedPlayer> Players { get; private set; } = [];

    public DateTimeOffset? UpdatedAt { get; private set; }

    public bool IsVisible => !_superseded && Players.Count > 0;

    public void Store(RemoteLeaderboard leaderboard)
    {
        Players = leaderboard.Players
            .Select(player => new ArchivedPlayer(
                player.GetValueOrDefault("name") as string ?? "",
                player.GetValueOrDefault("avatarColorHex") as string ?? "",
                Whole(player, "totalWins"),
                Whole(player, "gamesPlayed"),
                Whole(player, "secondPlaces"),
                Whole(player, "thirdPlaces"),
                Whole(player, "podiumPoints"),
                player.GetValueOrDefault("x01PPR") as double?))
            .ToList();
        UpdatedAt = leaderboard.UpdatedAt;
        Changed?.Invoke();
    }

    /// <summary>Les parties de l'archive sont désormais dans la base : la montrer ferait doublon.</summary>
    public void MarkSuperseded()
    {
        _superseded = true;
        Changed?.Invoke();
    }

    private static long Whole(IReadOnlyDictionary<string, object?> player, string key) =>
        player.GetValueOrDefault(key) as long? ?? 0;
}
