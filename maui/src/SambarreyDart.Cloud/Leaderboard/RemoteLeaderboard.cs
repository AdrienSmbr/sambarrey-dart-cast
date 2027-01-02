namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Le document <c>leaderboard/current</c> tel qu'il est en ligne : la date de dernière publication
/// et les joueurs en dictionnaires simples (mêmes clés que celles que la tablette publie, voir
/// LeaderboardPayload dans SambarreyDart.Data). Les entiers sont des <see cref="long"/>, les moyennes
/// et ratios des <see cref="double"/>.
/// </summary>
public sealed record RemoteLeaderboard(
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Players)
{
    /// <summary>
    /// Version du document chez Firestore (son <c>updateTime</c>, rendu tel quel) : l'écriture qui suit
    /// une lecture la cite, pour être refusée si quelqu'un a publié entre-temps.
    /// </summary>
    internal string? Version { get; init; }

    /// <summary>Somme des <c>gamesPlayed</c> : la « richesse » du classement, comparée avant d'écrire.</summary>
    public long TotalGamesPlayed => LeaderboardTotals.GamesPlayed(Players);
}
