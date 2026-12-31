using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Game;

/// <summary>
/// Relit le journal des lancers d'une partie terminée pour en tirer les chiffres
/// du détail d'historique : moyennes, meilleures volées, tours à vide, timeline.
///
/// Même principe que <see cref="GameReplay"/> côté partie en cours : rien n'est stocké, tout
/// se recalcule depuis les fléchettes. C'est ici et pas dans l'écran pour que ces
/// règles (qu'est-ce qu'une fléchette utile, un tour à vide…) soient testables
/// sans monter une interface.
/// </summary>
public static class MatchAnalysis
{
    private const string DefaultAvatarColor = "#FF6200EE";

    private static readonly HashSet<int> CricketTargets = [15, 16, 17, 18, 19, 20, 25];

    public static MatchAnalysisResult Analyse(
        GameType gameType,
        int startingScore,
        long? winnerId,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ThrowEntity> throws)
    {
        var isX01 = gameType.IsX01();
        var usefulTargets = UsefulTargets(gameType, players);

        var playersById = new Dictionary<long, ReplayPlayer>(players.Count);
        foreach (var player in players) playersById[player.PlayerId] = player;

        return new MatchAnalysisResult(
            PlayerStats(isX01, winnerId, playersById, usefulTargets, throws),
            Turns(isX01, startingScore, playersById, throws));
    }

    /// <summary>Chiffres qui comptent dans ce mode : une fléchette hors de cet ensemble ne sert à rien.</summary>
    private static HashSet<int> UsefulTargets(GameType gameType, IReadOnlyList<ReplayPlayer> players)
    {
        if (gameType.IsCricket()) return CricketTargets;
        if (gameType.IsKiller())
        {
            return players.Select(p => p.KillerTargetNumber).Where(n => n > 0).ToHashSet();
        }
        return [];
    }

    private static IReadOnlyList<MatchPlayerStats> PlayerStats(
        bool isX01,
        long? winnerId,
        Dictionary<long, ReplayPlayer> playersById,
        HashSet<int> usefulTargets,
        IReadOnlyList<ThrowEntity> throws)
    {
        return throws
            .GroupBy(t => t.PlayerId)
            .Select(group =>
            {
                var playerId = group.Key;
                var playerThrows = group.ToList();
                playersById.TryGetValue(playerId, out var player);
                var totalDarts = playerThrows.Count;
                var turns = playerThrows.GroupBy(t => t.TurnIndex).Select(turn => turn.ToList()).ToList();

                // Une volée bustée est annulée en entier, pas seulement la fléchette qui
                // a fait dépasser : ses trois fléchettes ont été lancées mais n'ont rien
                // retiré au score. Elles comptent donc au dénominateur de la moyenne,
                // jamais au numérateur : c'est la même définition que les statistiques
                // des fiches joueur, sans quoi le détail d'une partie et la fiche du
                // joueur annonçaient deux moyennes différentes sous le même nom.
                var scoringTurns = turns.Where(turn => !turn.Any(t => t.IsBust)).ToList();
                var totalScore = scoringTurns.Sum(TurnPoints);
                var ppd = totalDarts > 0 ? (float)totalScore / totalDarts : 0f;

                var validThrows = playerThrows.Where(t => !t.IsBust);
                var bestTurn = scoringTurns.Count > 0 ? scoringTurns.Max(TurnPoints) : 0;

                // Un triple reste un triple même dans une volée perdue : ces compteurs
                // décrivent le lancer, pas le score, et les statistiques des fiches
                // joueur les comptent déjà ainsi.
                var triples = playerThrows.Count(t => t.Multiplier == 3);
                var doubles = playerThrows.Count(t => t.Multiplier == 2);

                var zeros = playerThrows.Count(t => t.BaseValue == 0);
                var isWinner = winnerId == playerId;

                // Les fléchettes sont numérotées de 1 à 3 dans chaque volée : la dernière se cherche d'abord par sa volée.
                var lastValidDart = isWinner && isX01 ? validThrows.MaxBy(t => (t.TurnIndex, t.DartIndex)) : null;

                return new MatchPlayerStats
                {
                    PlayerId = playerId,
                    Name = player?.Name ?? "Joueur",
                    AvatarColorHex = player?.AvatarColorHex ?? DefaultAvatarColor,
                    IsWinner = isWinner,
                    TotalDarts = totalDarts,
                    TotalScore = totalScore,
                    Ppd = ppd,
                    Ppr = ppd * 3f,
                    BestTurnScore = bestTurn,
                    Triples = triples,
                    Doubles = doubles,
                    Zeros = zeros,
                    ZeroRatio = totalDarts > 0 ? (float)zeros / totalDarts * 100f : 0f,
                    Busts = playerThrows.Count(t => t.IsBust),
                    CheckoutDart = lastValidDart is null ? null : CheckoutLabel(lastValidDart),
                    UsefulHits = playerThrows.Count(t => IsUsefulDart(t, isX01, usefulTargets)),
                    EmptyTurns = turns.Count(turnDarts =>
                        turnDarts.Count >= 3 && !turnDarts.Any(t => IsUsefulDart(t, isX01, usefulTargets))),
                };
            })
            // Le vainqueur en tête : c'est la carte qu'on vient lire en premier.
            .OrderByDescending(stats => stats.IsWinner)
            .ToList();
    }

    private static IReadOnlyList<MatchTurn> Turns(
        bool isX01,
        int startingScore,
        Dictionary<long, ReplayPlayer> playersById,
        IReadOnlyList<ThrowEntity> throws)
    {
        // Le score restant se reconstitue volée après volée : il faut donc les
        // parcourir dans l'ordre réel des lancers, pas dans celui de la base.
        var grouped = throws
            .OrderBy(t => t.TurnIndex)
            .ThenBy(t => t.DartIndex)
            .GroupBy(t => (t.PlayerId, t.TurnIndex));

        var remainingByPlayer = new Dictionary<long, int>(playersById.Count);
        foreach (var playerId in playersById.Keys) remainingByPlayer[playerId] = startingScore;

        var turns = new List<MatchTurn>();
        foreach (var group in grouped)
        {
            var (playerId, turnIndex) = group.Key;
            var turnDarts = group.ToList();
            playersById.TryGetValue(playerId, out var player);
            var hasBust = turnDarts.Any(t => t.IsBust);
            var turnScore = turnDarts.Where(t => !t.IsBust).Sum(t => t.BaseValue * t.Multiplier);

            int? remainingAfter = null;
            if (isX01)
            {
                var before = remainingByPlayer.TryGetValue(playerId, out var held) ? held : startingScore;
                // Une volée bustée ne retire rien : le joueur repart de son score d'avant.
                var after = hasBust ? before : Math.Max(0, before - turnScore);
                remainingByPlayer[playerId] = after;
                remainingAfter = after;
            }

            turns.Add(new MatchTurn
            {
                TurnIndex = turnIndex,
                PlayerId = playerId,
                PlayerName = player?.Name ?? "Joueur",
                AvatarColorHex = player?.AvatarColorHex ?? DefaultAvatarColor,
                Darts = turnDarts,
                TurnScore = turnScore,
                HasBust = hasBust,
                RemainingScoreAfter = remainingAfter,
            });
        }
        return turns;
    }

    private static int TurnPoints(List<ThrowEntity> turn) => turn.Sum(t => t.BaseValue * t.Multiplier);

    /// <summary>
    /// Une fléchette a-t-elle eu un effet ?
    /// Au X01 tout ce qui marque des points compte ; ailleurs il faut avoir touché
    /// une cible du mode (chiffres du Cricket, chiffres attribués au Killer).
    /// </summary>
    private static bool IsUsefulDart(ThrowEntity dart, bool isX01, HashSet<int> usefulTargets) =>
        isX01
            ? dart.BaseValue * dart.Multiplier > 0 && !dart.IsBust
            : usefulTargets.Contains(dart.BaseValue);

    private static string CheckoutLabel(ThrowEntity dart) =>
        dart.BaseValue == 25 && dart.Multiplier == 2 ? "BULL (50)"
        : dart.BaseValue == 25 ? "25"
        : dart.Multiplier == 2 ? $"D{dart.BaseValue}"
        : dart.Multiplier == 3 ? $"T{dart.BaseValue}"
        : $"{dart.BaseValue}";
}
