namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Mesure de la richesse d'un classement : la somme des parties jouées. C'est elle qui décide si
/// un classement local a le droit de remplacer le classement en ligne.
/// </summary>
public static class LeaderboardTotals
{
    /// <summary>Clé du nombre de parties jouées dans la fiche d'un joueur.</summary>
    public const string GamesPlayedKey = "gamesPlayed";

    /// <summary>
    /// Somme des <c>gamesPlayed</c> de tous les joueurs. Une fiche sans cette clé, ou dont la
    /// valeur n'est pas un nombre, compte pour zéro.
    /// </summary>
    public static long GamesPlayed(IReadOnlyList<IReadOnlyDictionary<string, object?>> players)
    {
        ArgumentNullException.ThrowIfNull(players);

        long total = 0;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player is not null && player.TryGetValue(GamesPlayedKey, out var value))
            {
                total += ToLong(value);
            }
        }

        return total;
    }

    private static long ToLong(object? value) => value switch
    {
        long number => number,
        int number => number,
        short number => number,
        byte number => number,
        // Un classement réécrit par un autre client pourrait porter ses entiers en double.
        double number when !double.IsNaN(number) && !double.IsInfinity(number) => (long)number,
        float number when !float.IsNaN(number) && !float.IsInfinity(number) => (long)number,
        _ => 0,
    };
}
