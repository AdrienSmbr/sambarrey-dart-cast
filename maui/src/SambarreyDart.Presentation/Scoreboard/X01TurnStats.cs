using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>Une fléchette du journal, telle qu'enregistrée en base.</summary>
internal readonly record struct LoggedThrow(
    long PlayerId, int TurnIndex, int DartIndex, int BaseValue, int Multiplier, bool IsBust);

/// <summary>
/// Dernière volée et moyenne de chaque joueur dans la partie en cours.
///
/// Même définition que <see cref="MatchAnalysis"/> : une volée perdue (bust) compte ses fléchettes
/// mais ne rapporte aucun point.
/// </summary>
internal sealed record X01TurnStats(
    IReadOnlyDictionary<long, int> LastTurns, IReadOnlyDictionary<long, double> Averages)
{
    public static X01TurnStats Empty { get; } = new(new Dictionary<long, int>(), new Dictionary<long, double>());

    /// <param name="throws">Le journal, dans l'ordre où les fléchettes ont été lancées.</param>
    /// <param name="isOver">Partie gagnée : la dernière volée est finie, même à moins de trois fléchettes.</param>
    public static X01TurnStats Of(IReadOnlyList<LoggedThrow> throws, bool isOver)
    {
        var lastTurns = new Dictionary<long, int>();
        var totals = new Dictionary<long, (int Points, int Darts)>();

        for (var start = 0; start < throws.Count;)
        {
            var (playerId, turnIndex) = (throws[start].PlayerId, throws[start].TurnIndex);
            var points = 0;
            var isBust = false;
            var end = start;
            for (; end < throws.Count && throws[end].PlayerId == playerId && throws[end].TurnIndex == turnIndex; end++)
            {
                points += throws[end].BaseValue * throws[end].Multiplier;
                isBust |= throws[end].IsBust;
            }

            if (isBust) points = 0;
            var darts = end - start;
            var total = totals.GetValueOrDefault(playerId);
            totals[playerId] = (total.Points + points, total.Darts + darts);
            if (end < throws.Count || isBust || isOver || darts >= 3) lastTurns[playerId] = points;
            start = end;
        }

        var averages = new Dictionary<long, double>(totals.Count);
        foreach (var (playerId, total) in totals) averages[playerId] = total.Points * 3.0 / total.Darts;
        return new X01TurnStats(lastTurns, averages);
    }
}
