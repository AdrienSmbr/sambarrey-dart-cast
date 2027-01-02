using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// L'olympiade d'un bout à l'autre : équipes, scores, classement.
///
/// Rien n'est stocké calculé. Les points d'olympiade et le classement général se
/// refont à chaque appel à partir des scores bruts, et le score des fléchettes
/// se refait à partir des parties retenues : annuler un lancer gagnant dans une
/// partie retenue change donc le classement de l'olympiade tout seul, sans qu'il
/// faille repasser derrière.
/// </summary>
public static class OlympiadStateBuilder
{
    /// <summary>Construit l'état complet de l'écran à partir des données brutes.</summary>
    /// <param name="olympiad">La fiche de l'olympiade, ou null si elle n'existe plus.</param>
    /// <param name="players">Tous les joueurs connus de l'app.</param>
    /// <param name="dartsMatches">Les parties de fléchettes proposées au choix (voir <see cref="DartsMatchOptions"/>).</param>
    public static OlympiadUiState Build(
        OlympiadEntity? olympiad,
        IReadOnlyList<PlayerEntity> players,
        IReadOnlyList<DartsMatchOption> dartsMatches,
        OlympiadData data,
        OlympiadMatchData matchData)
    {
        var playersById = new Dictionary<long, PlayerEntity>();
        foreach (var player in players) playersById[player.Id] = player;

        var teamsById = new Dictionary<long, OlympiadTeamEntity>();
        foreach (var team in data.Teams) teamsById[team.Id] = team;

        var teamByPlayerId = new Dictionary<long, long>();
        foreach (var (teamId, playerIds) in data.MembersByTeam)
        {
            foreach (var playerId in playerIds) teamByPlayerId[playerId] = teamId;
        }

        var dartsScores = OlympiadScoring.DartsScores(data.Placements, teamByPlayerId);

        var matchRows = new List<OlympiadMatchRow>(matchData.Matches.Count);
        foreach (var match in matchData.Matches)
        {
            // Une rencontre dont une équipe a disparu ne s'affiche plus.
            if (!teamsById.TryGetValue(match.TeamAId, out var teamA)) continue;
            if (!teamsById.TryGetValue(match.TeamBId, out var teamB)) continue;

            IReadOnlyList<OlympiadMatchPlayerEntity> sides =
                matchData.PlayersByMatch.TryGetValue(match.Id, out var matchPlayers) ? matchPlayers : [];
            IReadOnlyList<OlympiadMatchSetEntity> sets =
                matchData.SetsByMatch.TryGetValue(match.Id, out var matchSets) ? matchSets : [];

            matchRows.Add(new OlympiadMatchRow(
                Id: match.Id,
                Sport: match.Sport,
                TeamAId: match.TeamAId,
                TeamBId: match.TeamBId,
                TeamAName: teamA.Name,
                TeamBName: teamB.Name,
                TeamAColorHex: teamA.ColorHex,
                TeamBColorHex: teamB.ColorHex,
                Sets: sets.OrderBy(set => set.SetIndex).Select(set => new SetScore(set.ScoreA, set.ScoreB)).ToList(),
                TeamAPlayers: KnownPlayers(sides.Where(side => side.IsTeamA).Select(side => side.PlayerId), playersById),
                TeamBPlayers: KnownPlayers(sides.Where(side => !side.IsTeamA).Select(side => side.PlayerId), playersById),
                PlayedAt: match.PlayedAt));
        }

        var matchScores = OlympiadScoring.MatchScores(matchRows.Select(row => row.ToResult()).ToList());

        // Saisie d'abord, puis les rencontres et les fléchettes par-dessus : un
        // score calculé l'emporte toujours sur un score saisi pour la même épreuve.
        var scores = new Dictionary<OlympiadSport, IReadOnlyDictionary<long, double>>();
        foreach (var (sport, byTeam) in data.ManualScores) scores[sport] = byTeam;
        foreach (var (sport, sportScores) in matchScores)
        {
            var byTeam = new Dictionary<long, double>();
            foreach (var score in sportScores) byTeam[score.TeamId] = score.Value;
            scores[sport] = byTeam;
        }

        if (dartsScores.Count > 0) scores[OlympiadSport.Darts] = dartsScores;

        var scoresBySport = new Dictionary<OlympiadSport, IReadOnlyList<SportScore>>();
        foreach (var (sport, byTeam) in scores)
        {
            scoresBySport[sport] = byTeam.Select(entry => new SportScore(entry.Key, entry.Value)).ToList();
        }

        var standings = new Dictionary<long, OlympiadStanding>();
        foreach (var standing in OlympiadScoring.Standings(data.Teams.Select(team => team.Id).ToList(), scoresBySport))
        {
            standings[standing.TeamId] = standing;
        }

        var rows = data.Teams
            .Select(team => new OlympiadTeamRow(
                Team: team,
                Members: KnownPlayers(
                    data.MembersByTeam.TryGetValue(team.Id, out var memberIds) ? memberIds : [],
                    playersById),
                Standing: standings.TryGetValue(team.Id, out var standing)
                    ? standing
                    : new OlympiadStanding(
                        TeamId: team.Id,
                        Rank: data.Teams.Count,
                        TotalPoints: 0,
                        PointsBySport: new Dictionary<OlympiadSport, int>(),
                        ValueBySport: new Dictionary<OlympiadSport, double>())))
            .OrderBy(row => row.Standing.Rank)
            .ThenBy(row => row.Team.OrderPosition)
            .ToList();

        return new OlympiadUiState
        {
            Olympiad = olympiad,
            Teams = rows,
            Scores = scores,
            Matches = matchRows,
            DartsMatches = dartsMatches,
            AllPlayers = players,
        };
    }

    /// <summary>Les joueurs encore connus de l'app, dans l'ordre donné ; un joueur supprimé disparaît.</summary>
    private static IReadOnlyList<PlayerEntity> KnownPlayers(
        IEnumerable<long> playerIds,
        Dictionary<long, PlayerEntity> playersById)
    {
        var known = new List<PlayerEntity>();
        foreach (var playerId in playerIds)
        {
            if (playersById.TryGetValue(playerId, out var player)) known.Add(player);
        }

        return known;
    }
}
