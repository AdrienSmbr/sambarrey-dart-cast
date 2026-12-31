using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Game;

/// <summary>
/// Classement final d'une partie : 1er, 2e, 3e… et pas seulement le vainqueur.
///
/// Chaque jeu a sa propre notion de « mieux classé » :
/// <list type="bullet">
/// <item><b>X01</b> : le score restant le plus bas ;</item>
/// <item><b>Cricket</b> : le plus de points, sauf en cut-throat où on en encaisse ;</item>
/// <item><b>Killer</b> : l'ordre inverse des éliminations, le dernier sorti finissant 2e.</item>
/// </list>
/// En duo, l'unité classée est l'équipe : tous ses membres reçoivent la même place.
/// </summary>
public static class FinalRanking
{
    private static readonly IReadOnlyDictionary<long, int> NoTeams = new Dictionary<long, int>();

    /// <returns>La place de chaque joueur (1 = vainqueur), par identifiant de joueur.</returns>
    public static IReadOnlyDictionary<long, int> Compute(
        GameType gameType,
        ReplayResult result,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null,
        bool isCutThroat = false)
    {
        var teams = gameType.IsTeamMode() ? teamByPlayerId ?? NoTeams : NoTeams;

        if (gameType.IsKiller()) return KillerRanking(result, teams);

        if (gameType.IsCricket())
        {
            return RankByScore(
                result.CricketPlayers.Select(p => (p.PlayerId, p.Score)).ToList(),
                result.WinnerId,
                lowerIsBetter: isCutThroat,
                teams);
        }

        return RankByScore(
            result.X01Players.Select(p => (p.PlayerId, Score: p.RemainingScore)).ToList(),
            result.WinnerId,
            lowerIsBetter: true,
            teams);
    }

    /// <summary>
    /// Au Killer le classement est chronologique : on survit ou on sort, et le
    /// dernier éliminé est le meilleur des perdants.
    ///
    /// On classe des <b>camps</b>, pas des joueurs : en duo, l'équipe entière
    /// partage la place de son meilleur membre. Sans ça, seul le lanceur de la
    /// fléchette gagnante était 1er, et comme la victoire se déduit du rang
    /// (à la clôture de la partie), son coéquipier repartait sans
    /// victoire ni podium d'une partie qu'il avait pourtant gagnée.
    ///
    /// Hors duo, chacun est son propre camp et le classement est inchangé.
    /// </summary>
    private static IReadOnlyDictionary<long, int> KillerRanking(
        ReplayResult result,
        IReadOnlyDictionary<long, int> teams)
    {
        // Négatif pour un camp d'équipe : les identifiants de joueur sont
        // toujours strictement positifs, aucune collision possible.
        long CampOf(long playerId) => teams.TryGetValue(playerId, out var team) ? -(long)team : playerId;

        var order = new List<long>();
        void Place(long camp)
        {
            if (!order.Contains(camp)) order.Add(camp);
        }

        if (result.WinnerId is { } winnerId) order.Add(CampOf(winnerId));

        // Partie interrompue avant la fin : les camps encore debout se placent
        // derrière le vainqueur mais devant tous les sortis. Les ajouter en
        // dernier, après l'ordre des sorties, revenait à classer un joueur
        // sorti au premier tour au-dessus d'un survivant.
        foreach (var player in result.KillerPlayers)
        {
            if (!result.EliminationOrder.Contains(player.PlayerId)) Place(CampOf(player.PlayerId));
        }

        // Puis les camps sortis, du dernier au premier : au Killer, survivre
        // plus longtemps est le seul critère qui départage les perdants. Un
        // camp tombe avec son DERNIER chiffre, d'où le parcours à l'envers.
        for (var i = result.EliminationOrder.Count - 1; i >= 0; i--)
        {
            Place(CampOf(result.EliminationOrder[i]));
        }

        var ranks = new Dictionary<long, int>();
        foreach (var player in result.KillerPlayers)
        {
            var position = order.IndexOf(CampOf(player.PlayerId));
            if (position >= 0) ranks[player.PlayerId] = position + 1;
        }
        return ranks;
    }

    /// <summary>Un concurrent classé : un joueur en solo, une équipe entière en duo.</summary>
    private sealed record Contender(IReadOnlyList<long> PlayerIds, int Score);

    private static IReadOnlyDictionary<long, int> RankByScore(
        IReadOnlyList<(long PlayerId, int Score)> scores,
        long? winnerId,
        bool lowerIsBetter,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        var ranks = new Dictionary<long, int>();
        if (scores.Count == 0) return ranks;

        List<Contender> contenders;
        if (teamByPlayerId.Count == 0)
        {
            contenders = scores.Select(s => new Contender([s.PlayerId], s.Score)).ToList();
        }
        else
        {
            contenders = scores
                .GroupBy(s => teamByPlayerId.TryGetValue(s.PlayerId, out var team) ? team : 0)
                // Les coéquipiers portent déjà le même score : le premier suffit.
                .Select(members => new Contender(members.Select(m => m.PlayerId).ToList(), members.First().Score))
                .ToList();
        }

        bool IsWinner(Contender c) => winnerId is { } id && c.PlayerIds.Contains(id);

        // Le vainqueur passe devant quoi qu'il arrive : au Cricket on peut gagner
        // sans avoir le plus gros total, et au X01 son score tombe à 0.
        // Tri stable : à égalité, l'ordre de passage est conservé.
        var winnerFirst = contenders.OrderByDescending(IsWinner);
        var sorted = lowerIsBetter
            ? winnerFirst.ThenBy(c => c.Score)
            : winnerFirst.ThenByDescending(c => c.Score);

        var rank = 0;
        var placed = 0;
        (bool IsWinner, int Score)? previousKey = null;

        foreach (var contender in sorted)
        {
            var key = (IsWinner(contender), contender.Score);
            placed += 1;
            // Classement sportif : deux ex æquo partagent la place et la suivante saute.
            if (key != previousKey)
            {
                rank = placed;
                previousKey = key;
            }
            foreach (var playerId in contender.PlayerIds) ranks[playerId] = rank;
        }

        return ranks;
    }
}
