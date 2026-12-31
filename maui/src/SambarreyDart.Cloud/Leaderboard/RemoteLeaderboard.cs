namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Le document <c>leaderboard/current</c> tel qu'il est en ligne : la date de dernière publication
/// et les joueurs en dictionnaires simples (mêmes clés que celles que la tablette publie, voir
/// LeaderboardPayload dans l'ancienne app). Les entiers sont des <see cref="long"/>, les moyennes
/// et ratios des <see cref="double"/>.
/// </summary>
public sealed record RemoteLeaderboard(
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Players)
{
    /// <summary>Date de dernière publication en millisecondes epoch, comme les horodatages de la base.</summary>
    public long? UpdatedAtMillis => UpdatedAt?.ToUnixTimeMilliseconds();

    /// <summary>Somme des <c>gamesPlayed</c> : la « richesse » du classement, comparée avant d'écrire.</summary>
    public long TotalGamesPlayed => LeaderboardTotals.GamesPlayed(Players);
}
