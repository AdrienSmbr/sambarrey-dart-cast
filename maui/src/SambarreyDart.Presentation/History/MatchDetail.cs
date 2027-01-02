using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.History;

public enum StatTone
{
    Normal,
    Highlight,
    Error,
}

public sealed record StatLine(string Label, string Value, StatTone Tone = StatTone.Normal, bool StartsGroup = false);

/// <summary>Une place du classement de la partie. En duo, les coéquipiers partagent la leur.</summary>
public sealed record RankingLine(long PlayerId, string Name, string ColorHex, string Rank, string? Team, bool IsWinner);

public sealed record PlayerStatCard(
    long PlayerId, string Name, string ColorHex, bool IsWinner, IReadOnlyList<StatLine> Lines);

public enum DartKind
{
    Single,
    Double,
    Triple,
    Miss,
    Bust,

    /// <summary>Fléchette jamais lancée : la volée s'est arrêtée avant.</summary>
    Empty,
}

public sealed record DartCell(string Label, DartKind Kind);

public sealed record TurnLine(
    int Key, string Name, string ColorHex, string Title, IReadOnlyList<DartCell> Darts,
    string Score, string? Remaining, bool IsBust, bool IsBig);

/// <summary>Le détail d'une partie, mis en forme à partir de l'analyse du domaine.</summary>
public sealed record MatchDetail
{
    private const int DartsPerTurn = 3;
    private const int BigTurn = 100;
    private static readonly DartCell EmptyDart = new("–", DartKind.Empty);

    /// <summary>« 45 fléchettes • 15 volées ».</summary>
    public required string Summary { get; init; }

    /// <summary>Vide tant que la partie n'est pas finie.</summary>
    public required IReadOnlyList<RankingLine> Ranking { get; init; }

    public required IReadOnlyList<PlayerStatCard> Stats { get; init; }
    public required IReadOnlyList<TurnLine> Turns { get; init; }

    public static MatchDetail Build(
        MatchEntity match,
        IReadOnlyList<MatchPlayerEntity> matchPlayers,
        IReadOnlyList<PlayerEntity> players,
        IReadOnlyList<ThrowEntity> throws)
    {
        var playersById = players.ToDictionary(player => player.Id);
        var replayPlayers = matchPlayers
            .Where(entry => playersById.ContainsKey(entry.PlayerId))
            .Select(entry => new ReplayPlayer(
                entry.PlayerId, playersById[entry.PlayerId].Name, playersById[entry.PlayerId].AvatarColorHex,
                entry.KillerTargetNumber))
            .ToList();
        var analysis = MatchAnalysis.Analyse(
            match.GameType, match.StartingScore, match.WinnerPlayerId, replayPlayers, throws);
        var winners = matchPlayers.Where(entry => entry.IsWinner).Select(entry => entry.PlayerId).ToHashSet();
        if (match.WinnerPlayerId is { } winnerId) winners.Add(winnerId);

        var ordered = matchPlayers
            .Where(entry => playersById.ContainsKey(entry.PlayerId))
            // Les parties les plus anciennes n'ont pas de places : le vainqueur passe devant, les autres suivent.
            .OrderBy(entry => entry.FinalRank > 0 ? entry.FinalRank : winners.Contains(entry.PlayerId) ? 1 : int.MaxValue)
            .ThenBy(entry => entry.OrderPosition)
            .ToList();
        var order = new Dictionary<long, int>(ordered.Count);
        foreach (var entry in ordered) order[entry.PlayerId] = order.Count;

        return new MatchDetail
        {
            Summary = $"{FrenchText.Count(throws.Count, "fléchette", "fléchettes")}  •  "
                + FrenchText.Count(analysis.Turns.Count, "volée", "volées"),
            Ranking = match.Status == MatchStatus.Completed ? BuildRanking(ordered, playersById, winners) : [],
            // Même ordre que le classement, pour passer de l'un à l'autre sans chercher.
            Stats = analysis.PlayerStats
                .OrderBy(stats => order.GetValueOrDefault(stats.PlayerId, int.MaxValue))
                .Select(stats => BuildCard(match.GameType, stats, winners.Contains(stats.PlayerId)))
                .ToList(),
            Turns = BuildTurns(match, matchPlayers, analysis.Turns),
        };
    }

    private static List<RankingLine> BuildRanking(
        IReadOnlyList<MatchPlayerEntity> ordered, Dictionary<long, PlayerEntity> playersById, HashSet<long> winners) =>
        ordered
            .Select(entry =>
            {
                var isWinner = winners.Contains(entry.PlayerId);
                var rank = entry.FinalRank > 0 ? entry.FinalRank : isWinner ? 1 : 0;
                return new RankingLine(
                    entry.PlayerId,
                    playersById[entry.PlayerId].Name,
                    playersById[entry.PlayerId].AvatarColorHex,
                    rank > 0 ? FrenchText.Ordinal(rank) : "–",
                    entry.TeamNumber > 0 ? TeamPalette.LabelOf(entry.TeamNumber) : null,
                    isWinner);
            })
            .ToList();

    /// <summary>Chaque mode ne montre que ce qui a du sens : un total de points ne veut rien dire au Killer.</summary>
    private static PlayerStatCard BuildCard(GameType type, MatchPlayerStats stats, bool isWinner)
    {
        var lines = new List<StatLine> { new("Fléchettes tirées", $"{stats.TotalDarts}") };
        if (type.IsX01())
        {
            lines.Add(new("Score total marqué", $"{stats.TotalScore} pts"));
            lines.Add(new("Moyenne / Fléchette (PPD)", $"{FrenchNumber.Format(stats.Ppd, 1)} pts", StatTone.Highlight));
            lines.Add(new("Moyenne / Volée (PPR)", $"{FrenchNumber.Format(stats.Ppr, 1)} pts", StatTone.Highlight));
            lines.Add(new("Meilleure volée", $"{stats.BestTurnScore} pts"));
        }

        if (type.IsCricket())
        {
            lines.Add(new("Cibles touchées", $"{stats.UsefulHits}", StatTone.Highlight));
            lines.Add(new("Hors cible", $"{stats.TotalDarts - stats.UsefulHits}"));
        }

        if (type.IsKiller()) lines.Add(new("Chiffres touchés", $"{stats.UsefulHits}", StatTone.Highlight));

        lines.Add(new("Triples", $"{stats.Triples}", StartsGroup: true));
        lines.Add(new("Doubles", $"{stats.Doubles}"));
        lines.Add(new("Ratés (0)", $"{stats.Zeros} ({FrenchNumber.Format(stats.ZeroRatio, 1)}%)"));
        lines.Add(new("Tours à vide", $"{stats.EmptyTurns}", stats.EmptyTurns > 0 ? StatTone.Error : StatTone.Normal));
        if (type.IsX01() && stats.Busts > 0) lines.Add(new("Busts", $"{stats.Busts}", StatTone.Error));
        if (stats.CheckoutDart is { } checkout) lines.Add(new("Finition (Checkout)", checkout, StatTone.Highlight));

        return new PlayerStatCard(stats.PlayerId, stats.Name, stats.AvatarColorHex, isWinner, lines);
    }

    private static List<TurnLine> BuildTurns(
        MatchEntity match, IReadOnlyList<MatchPlayerEntity> matchPlayers, IReadOnlyList<MatchTurn> turns)
    {
        // L'analyse compte le reste joueur par joueur. En duo le score est commun : on le refait par équipe.
        var teamByPlayer = match.GameType == GameType.X01Team
            ? matchPlayers.Where(entry => entry.TeamNumber > 0).ToDictionary(entry => entry.PlayerId, entry => entry.TeamNumber)
            : [];
        var remainingByTeam = new Dictionary<int, int>();

        var lines = new List<TurnLine>(turns.Count);
        foreach (var turn in turns)
        {
            var remaining = turn.RemainingScoreAfter;
            if (teamByPlayer.TryGetValue(turn.PlayerId, out var team))
            {
                var before = remainingByTeam.GetValueOrDefault(team, match.StartingScore);
                remaining = turn.HasBust ? before : Math.Max(0, before - turn.TurnScore);
                remainingByTeam[team] = remaining.Value;
            }

            var darts = turn.Darts.Select(Cell).ToList();
            while (darts.Count < DartsPerTurn) darts.Add(EmptyDart);

            lines.Add(new TurnLine(
                lines.Count,
                turn.PlayerName,
                turn.AvatarColorHex,
                $"Volée #{turn.TurnIndex}",
                darts,
                turn.HasBust ? "BUST" : $"+{turn.TurnScore} pts",
                remaining switch { null => null, 0 => "Gagné !", _ => $"Restant : {remaining}" },
                turn.HasBust,
                !turn.HasBust && turn.TurnScore >= BigTurn));
        }

        return lines;
    }

    private static DartCell Cell(ThrowEntity dart) => dart switch
    {
        { IsBust: true } => new("BUST", DartKind.Bust),
        { BaseValue: 0 } => new("0", DartKind.Miss),
        { BaseValue: 25, Multiplier: 2 } => new("BULL", DartKind.Double),
        { Multiplier: 3 } => new($"T{dart.BaseValue}", DartKind.Triple),
        { Multiplier: 2 } => new($"D{dart.BaseValue}", DartKind.Double),
        _ => new($"{dart.BaseValue}", DartKind.Single),
    };
}
