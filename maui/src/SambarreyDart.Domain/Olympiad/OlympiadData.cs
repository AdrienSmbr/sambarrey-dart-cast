using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>Ce qui vient de l'olympiade elle-même : équipes, membres, scores saisis, places aux fléchettes.</summary>
/// <param name="MembersByTeam">Identifiants des joueurs, par identifiant d'équipe.</param>
/// <param name="ManualScores">Scores saisis à la main, par épreuve puis par équipe.</param>
/// <param name="Placements">Places des joueurs dans les parties de fléchettes retenues.</param>
public sealed record OlympiadData(
    IReadOnlyList<OlympiadTeamEntity> Teams,
    IReadOnlyDictionary<long, IReadOnlyList<long>> MembersByTeam,
    IReadOnlyDictionary<OlympiadSport, IReadOnlyDictionary<long, double>> ManualScores,
    IReadOnlyList<DartsPlacement> Placements)
{
    /// <summary>Range les lignes brutes de la base dans la forme attendue par <see cref="OlympiadStateBuilder"/>.</summary>
    public static OlympiadData From(
        IReadOnlyList<OlympiadTeamEntity> teams,
        IReadOnlyList<OlympiadTeamMemberEntity> members,
        IReadOnlyList<OlympiadScoreEntity> scores,
        IReadOnlyList<DartsPlacement> placements)
    {
        var membersByTeam = new Dictionary<long, IReadOnlyList<long>>();
        foreach (var member in members)
        {
            if (!membersByTeam.TryGetValue(member.TeamId, out var playerIds))
            {
                playerIds = new List<long>();
                membersByTeam[member.TeamId] = playerIds;
            }

            ((List<long>)playerIds).Add(member.PlayerId);
        }

        // Les épreuves calculées (fléchettes) et celles qui se jouent en
        // rencontres n'ont pas de score saisi : un score écrit à la main
        // pour elles serait écrasé au prochain rendu, autant ne jamais le lire.
        var manualScores = new Dictionary<OlympiadSport, IReadOnlyDictionary<long, double>>();
        foreach (var score in scores)
        {
            if (score.Sport.IsComputed() || score.Sport.PlaysMatches()) continue;

            if (!manualScores.TryGetValue(score.Sport, out var byTeam))
            {
                byTeam = new Dictionary<long, double>();
                manualScores[score.Sport] = byTeam;
            }

            ((Dictionary<long, double>)byTeam)[score.TeamId] = score.Value;
        }

        return new OlympiadData(teams, membersByTeam, manualScores, placements);
    }
}

/// <summary>Les rencontres et tout ce qui s'y rattache.</summary>
public sealed record OlympiadMatchData(
    IReadOnlyList<OlympiadMatchEntity> Matches,
    IReadOnlyDictionary<long, IReadOnlyList<OlympiadMatchSetEntity>> SetsByMatch,
    IReadOnlyDictionary<long, IReadOnlyList<OlympiadMatchPlayerEntity>> PlayersByMatch)
{
    /// <summary>Aucune rencontre.</summary>
    public static OlympiadMatchData Empty { get; } = From([], [], []);

    /// <summary>Range les lignes brutes de la base par rencontre.</summary>
    public static OlympiadMatchData From(
        IReadOnlyList<OlympiadMatchEntity> matches,
        IReadOnlyList<OlympiadMatchSetEntity> sets,
        IReadOnlyList<OlympiadMatchPlayerEntity> players)
    {
        var setsByMatch = new Dictionary<long, IReadOnlyList<OlympiadMatchSetEntity>>();
        foreach (var group in sets.GroupBy(set => set.MatchId))
        {
            setsByMatch[group.Key] = group.ToList();
        }

        var playersByMatch = new Dictionary<long, IReadOnlyList<OlympiadMatchPlayerEntity>>();
        foreach (var group in players.GroupBy(player => player.MatchId))
        {
            playersByMatch[group.Key] = group.ToList();
        }

        return new OlympiadMatchData(matches, setsByMatch, playersByMatch);
    }
}
