using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// Le classement d'une olympiade.
///
/// Deux règles, et rien d'autre :
///
/// 1. Dans une épreuve, on range les équipes par score décroissant. La
///    meilleure prend autant de points qu'il y a d'équipes classées, la suivante
///    un de moins, et ainsi de suite jusqu'à 1. Deux équipes à égalité prennent
///    les mêmes points et la place suivante saute d'autant (classement sportif :
///    1, 1, 3).
/// 2. Au général, on additionne les points des cinq épreuves.
///
/// Le score brut ne pèse donc jamais directement sur le général : gagner le
/// ping-pong 21-19 rapporte exactement ce que rapporte un 21-0, ce qui est le
/// propre d'une olympiade. Sinon une seule épreuve à gros chiffres (la pétanque
/// à 13 face aux fléchettes à plusieurs centaines) déciderait de tout.
///
/// Une équipe sans score dans une épreuve n'y marque rien, mais reste au général :
/// elle a juste manqué l'épreuve.
///
/// Tout se recalcule à partir des scores, jamais des points stockés : corriger un
/// score corrige le classement, sans rattrapage à faire ailleurs.
/// </summary>
public static class OlympiadScoring
{
    /// <summary>Points rapportés à chaque équipe par une épreuve. Voir la règle 1 ci-dessus.</summary>
    public static IReadOnlyList<SportResult> RankSport(IReadOnlyList<SportScore> scores)
    {
        if (scores.Count == 0) return [];

        // Tri stable, comme sortedByDescending : à score égal, l'ordre d'arrivée est gardé.
        var sorted = scores.OrderByDescending(score => score.Value).ToList();
        var count = sorted.Count;

        var results = new List<SportResult>(count);
        var currentRank = 1;
        for (var index = 0; index < count; index++)
        {
            var score = sorted[index];
            // Même score que l'équipe précédente = même place. Le compteur ne
            // repart qu'au premier score réellement inférieur, en sautant les
            // places consommées par l'égalité.
            if (index > 0 && score.Value != sorted[index - 1].Value)
            {
                currentRank = index + 1;
            }

            results.Add(new SportResult(
                TeamId: score.TeamId,
                Value: score.Value,
                Rank: currentRank,
                Points: count - currentRank + 1));
        }

        return results;
    }

    /// <summary>Classement général.</summary>
    /// <param name="teamIds">Toutes les équipes de l'olympiade, y compris celles qui
    /// n'ont encore aucun score : elles doivent apparaître au classement, à zéro.</param>
    /// <param name="scoresBySport">Les scores saisis (ou calculés pour les fléchettes).</param>
    public static IReadOnlyList<OlympiadStanding> Standings(
        IReadOnlyList<long> teamIds,
        IReadOnlyDictionary<OlympiadSport, IReadOnlyList<SportScore>> scoresBySport)
    {
        var knownTeams = new HashSet<long>(teamIds);

        // Les scores d'équipes étrangères à l'olympiade sont écartés AVANT le
        // barème : sinon ils gonfleraient les points de l'épreuve.
        var resultsBySport = new List<(OlympiadSport Sport, Dictionary<long, SportResult> Results)>(scoresBySport.Count);
        foreach (var (sport, scores) in scoresBySport)
        {
            var results = new Dictionary<long, SportResult>();
            foreach (var result in RankSport(scores.Where(score => knownTeams.Contains(score.TeamId)).ToList()))
            {
                results[result.TeamId] = result;
            }

            resultsBySport.Add((sport, results));
        }

        var totals = new List<(long TeamId, Dictionary<OlympiadSport, int> Points, Dictionary<OlympiadSport, double> Values, int Total)>(teamIds.Count);
        foreach (var teamId in teamIds)
        {
            var points = new Dictionary<OlympiadSport, int>();
            var values = new Dictionary<OlympiadSport, double>();
            var total = 0;
            foreach (var (sport, results) in resultsBySport)
            {
                if (!results.TryGetValue(teamId, out var result)) continue;
                points[sport] = result.Points;
                values[sport] = result.Value;
                total += result.Points;
            }

            totals.Add((teamId, points, values, total));
        }

        var sorted = totals.OrderByDescending(entry => entry.Total).ToList();

        var standings = new List<OlympiadStanding>(sorted.Count);
        var currentRank = 1;
        for (var index = 0; index < sorted.Count; index++)
        {
            var (teamId, points, values, total) = sorted[index];
            if (index > 0 && total != sorted[index - 1].Total)
            {
                currentRank = index + 1;
            }

            standings.Add(new OlympiadStanding(
                TeamId: teamId,
                Rank: currentRank,
                TotalPoints: total,
                PointsBySport: points,
                ValueBySport: values));
        }

        return standings;
    }

    /// <summary>
    /// Score des épreuves qui se jouent en rencontres, épreuve par épreuve.
    ///
    /// Le score d'une équipe dans l'épreuve, c'est son nombre de victoires :
    /// une par match gagné, une demie en cas d'égalité de manches (le baby-foot
    /// se joue en deux manches, 1-1 arrive). Le détail des manches n'entre pas
    /// dans le compte : gagner 2-0 ou 2-1 reste une victoire, comme partout
    /// ailleurs dans cette olympiade.
    ///
    /// Une équipe qui a joué apparaît toujours, même à zéro victoire : elle a
    /// disputé l'épreuve, elle doit y être classée dernière plutôt qu'absente.
    /// Les rencontres programmées mais pas encore jouées ne comptent pour rien,
    /// sans quoi tout le monde serait à égalité avant le premier point.
    /// </summary>
    public static IReadOnlyDictionary<OlympiadSport, IReadOnlyList<SportScore>> MatchScores(
        IReadOnlyList<OlympiadMatchResult> matches)
    {
        var scores = new Dictionary<OlympiadSport, IReadOnlyList<SportScore>>();

        foreach (var sportMatches in matches.Where(match => match.IsPlayed).GroupBy(match => match.Sport))
        {
            // L'ordre d'apparition des équipes est gardé à part : c'est lui qui
            // départage l'affichage à égalité de victoires.
            var order = new List<long>();
            var wins = new Dictionary<long, double>();

            foreach (var match in sportMatches)
            {
                // Présence d'abord : les deux équipes sont classées, même
                // celle qui repart sans rien.
                if (wins.TryAdd(match.TeamAId, 0.0)) order.Add(match.TeamAId);
                if (wins.TryAdd(match.TeamBId, 0.0)) order.Add(match.TeamBId);

                if (match.IsDraw)
                {
                    wins[match.TeamAId] += 0.5;
                    wins[match.TeamBId] += 0.5;
                }
                else if (match.WinnerTeamId is { } winner)
                {
                    wins[winner] += 1.0;
                }
            }

            scores[sportMatches.Key] = order.Select(teamId => new SportScore(teamId, wins[teamId])).ToList();
        }

        return scores;
    }

    /// <summary>
    /// Score de l'épreuve fléchettes, déduit des parties retenues.
    ///
    /// Dans chaque partie, un joueur rapporte à son équipe (nombre de
    /// participants - sa place + 1) points : le vainqueur d'une partie à quatre
    /// en vaut 4, le dernier 1. Une place inconnue (partie non terminée) ne
    /// rapporte rien.
    ///
    /// Compter les seules victoires aurait rendu identiques une équipe deuxième
    /// partout et une équipe dernière partout ; compter les points marqués aurait
    /// favorisé le 501 sur le Killer. La place, elle, veut dire la même chose
    /// dans tous les modes.
    ///
    /// Un joueur qui n'est dans aucune équipe est ignoré, et une partie où
    /// personne de l'olympiade n'a joué ne rapporte donc rien à personne.
    /// </summary>
    /// <returns>Score par identifiant d'équipe.</returns>
    public static IReadOnlyDictionary<long, double> DartsScores(
        IReadOnlyList<DartsPlacement> placements,
        IReadOnlyDictionary<long, long> teamByPlayerId)
    {
        var participantsByMatch = new Dictionary<long, int>();
        foreach (var placement in placements)
        {
            participantsByMatch[placement.MatchId] = participantsByMatch.GetValueOrDefault(placement.MatchId) + 1;
        }

        var totals = new Dictionary<long, double>();
        foreach (var placement in placements)
        {
            if (placement.Rank <= 0) continue;
            if (!teamByPlayerId.TryGetValue(placement.PlayerId, out var teamId)) continue;
            if (!participantsByMatch.TryGetValue(placement.MatchId, out var participants)) continue;

            var points = Math.Max(0, participants - placement.Rank + 1);
            totals[teamId] = totals.GetValueOrDefault(teamId) + points;
        }

        return totals;
    }
}
