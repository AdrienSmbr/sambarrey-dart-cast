using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Olympiad;

namespace SambarreyDart.Domain.Tests.Olympiad;

/// <summary>
/// Le classement d'une olympiade.
///
/// Ce calcul est le seul juge de l'olympiade : personne ne le refait à la main
/// pendant la soirée, et une erreur ici couronne tranquillement la mauvaise
/// équipe. D'où des cas écrits avec des scores qui ne se ressemblent pas, un
/// ping-pong à 21 et une pétanque à 13, comme dans la vraie vie, pour vérifier
/// que ce sont bien les places qui comptent et jamais les scores bruts.
/// </summary>
public class OlympiadScoringTests
{
    private static IReadOnlyDictionary<OlympiadSport, IReadOnlyList<SportScore>> Scores(
        params (OlympiadSport Sport, SportScore[] Scores)[] entries)
    {
        var map = new Dictionary<OlympiadSport, IReadOnlyList<SportScore>>();
        foreach (var (sport, scores) in entries) map[sport] = scores;
        return map;
    }

    private static OlympiadMatchResult PingPong(long teamA, long teamB, params SetScore[] sets) =>
        new(OlympiadSport.PingPong, teamA, teamB, sets);

    [Fact]
    public void Le_meilleur_score_d_une_épreuve_prend_autant_de_points_qu_il_y_a_d_équipes()
    {
        var results = OlympiadScoring.RankSport(
            [new SportScore(1L, 21.0), new SportScore(2L, 15.0), new SportScore(3L, 9.0)])
            .ToDictionary(result => result.TeamId);

        Assert.Equal(3, results[1L].Points);
        Assert.Equal(2, results[2L].Points);
        Assert.Equal(1, results[3L].Points);

        Assert.Equal(1, results[1L].Rank);
        Assert.Equal(3, results[3L].Rank);
    }

    [Fact]
    public void Les_équipes_à_égalité_partagent_la_place_et_la_suivante_la_saute()
    {
        var results = OlympiadScoring.RankSport(
            [new SportScore(1L, 21.0), new SportScore(2L, 21.0), new SportScore(3L, 9.0)])
            .ToDictionary(result => result.TeamId);

        Assert.Equal(1, results[1L].Rank);
        Assert.Equal(1, results[2L].Rank);
        Assert.Equal(3, results[3L].Rank);

        // Deux premières à 3 points, et la troisième prend bien 1 point, pas 2.
        Assert.Equal(3, results[1L].Points);
        Assert.Equal(3, results[2L].Points);
        Assert.Equal(1, results[3L].Points);
    }

    [Fact]
    public void Une_victoire_large_vaut_exactement_une_victoire_serrée()
    {
        var narrow = OlympiadScoring.RankSport([new SportScore(1L, 21.0), new SportScore(2L, 19.0)]);
        var crushing = OlympiadScoring.RankSport([new SportScore(1L, 21.0), new SportScore(2L, 0.0)]);

        Assert.Equal(narrow.First(r => r.TeamId == 1L).Points, crushing.First(r => r.TeamId == 1L).Points);
        Assert.Equal(narrow.First(r => r.TeamId == 2L).Points, crushing.First(r => r.TeamId == 2L).Points);
    }

    [Fact]
    public void Une_épreuve_sans_score_ne_classe_personne()
    {
        Assert.Empty(OlympiadScoring.RankSport([]));
    }

    [Fact]
    public void Le_général_additionne_les_points_de_chaque_épreuve()
    {
        var standings = OlympiadScoring.Standings(
            teamIds: [1L, 2L, 3L],
            scoresBySport: Scores(
                // Ping-pong : 1 gagne (3 pts), 2 deuxième (2), 3 dernière (1).
                (OlympiadSport.PingPong, [new SportScore(1L, 21.0), new SportScore(2L, 18.0), new SportScore(3L, 11.0)]),
                // Pétanque : 3 gagne (3 pts), 2 deuxième (2), 1 dernière (1).
                (OlympiadSport.Petanque, [new SportScore(3L, 13.0), new SportScore(2L, 11.0), new SportScore(1L, 7.0)])))
            .ToDictionary(standing => standing.TeamId);

        Assert.Equal(4, standings[1L].TotalPoints);
        Assert.Equal(4, standings[2L].TotalPoints);
        Assert.Equal(4, standings[3L].TotalPoints);

        // Trois équipes à égalité parfaite : toutes premières, aucune deuxième.
        Assert.All(standings.Values, standing => Assert.Equal(1, standing.Rank));
    }

    [Fact]
    public void Une_équipe_qui_a_manqué_une_épreuve_apparaît_quand_même_simplement_sans_points()
    {
        var standings = OlympiadScoring.Standings(
            teamIds: [1L, 2L],
            scoresBySport: Scores((OlympiadSport.Volley, [new SportScore(1L, 25.0)])))
            .ToDictionary(standing => standing.TeamId);

        Assert.Equal(1, standings[1L].TotalPoints);
        Assert.Equal(0, standings[2L].TotalPoints);

        Assert.False(standings[2L].PointsBySport.ContainsKey(OlympiadSport.Volley));
        Assert.Equal(2, standings[2L].Rank);
    }

    [Fact]
    public void Le_score_brut_est_gardé_à_côté_des_points_pour_justifier_la_place()
    {
        var standings = OlympiadScoring.Standings(
            teamIds: [1L],
            scoresBySport: Scores((OlympiadSport.BabyFoot, [new SportScore(1L, 10.0)])));

        Assert.Equal(10.0, Assert.Single(standings).ValueBySport[OlympiadSport.BabyFoot], 3);
    }

    [Fact]
    public void Un_score_qui_n_appartient_à_aucune_équipe_de_l_olympiade_est_ignoré()
    {
        var standings = OlympiadScoring.Standings(
            teamIds: [1L],
            // 99 est une équipe d'une autre olympiade : elle ne doit ni apparaître,
            // ni gonfler le barème de l'épreuve (sinon 1 prendrait 2 points).
            scoresBySport: Scores((OlympiadSport.Volley, [new SportScore(1L, 25.0), new SportScore(99L, 40.0)])));

        Assert.Single(standings);
        Assert.Equal(1, standings[0].TotalPoints);
    }

    [Fact]
    public void À_égalité_de_total_le_général_garde_l_ordre_des_équipes_et_saute_la_place_suivante()
    {
        var standings = OlympiadScoring.Standings(
            teamIds: [1L, 2L, 3L],
            scoresBySport: Scores(
                (OlympiadSport.Petanque, [new SportScore(2L, 13.0), new SportScore(3L, 13.0), new SportScore(1L, 4.0)])));

        Assert.Equal([2L, 3L, 1L], standings.Select(standing => standing.TeamId));
        Assert.Equal([1, 1, 3], standings.Select(standing => standing.Rank));
        Assert.Equal([3, 3, 1], standings.Select(standing => standing.TotalPoints));
    }

    // ---------------------------------------------------------- RENCONTRES

    [Fact]
    public void Une_épreuve_jouée_en_rencontres_se_note_aux_victoires_pas_aux_manches()
    {
        IReadOnlyList<OlympiadMatchResult> matches =
        [
            // Les Bleus gagnent largement, puis de justesse : deux victoires.
            PingPong(1L, 2L, (21, 3), (21, 5)),
            PingPong(1L, 2L, (19, 21), (21, 19), (21, 19)),
        ];

        var scores = OlympiadScoring.MatchScores(matches)[OlympiadSport.PingPong]
            .ToDictionary(score => score.TeamId, score => score.Value);

        Assert.Equal(2.0, scores[1L], 3);
        Assert.Equal(0.0, scores[2L], 3);
    }

    [Fact]
    public void Une_équipe_qui_a_tout_perdu_reste_classée_dans_l_épreuve()
    {
        var scores = OlympiadScoring.MatchScores([PingPong(1L, 2L, (21, 10), (21, 12))])[OlympiadSport.PingPong];

        // Absente de l'épreuve, l'équipe 2 y aurait 0 point *et* aucune place ;
        // battue, elle doit être classée dernière de l'épreuve.
        Assert.Equal(new HashSet<long> { 1L, 2L }, scores.Select(score => score.TeamId).ToHashSet());

        var points = OlympiadScoring.RankSport(scores).ToDictionary(result => result.TeamId, result => result.Points);
        Assert.Equal(2, points[1L]);
        Assert.Equal(1, points[2L]);
    }

    [Fact]
    public void Un_baby_foot_à_égalité_partage_la_victoire()
    {
        // Le baby-foot se joue en deux manches : une chacune, personne ne gagne.
        var match = new OlympiadMatchResult(
            Sport: OlympiadSport.BabyFoot,
            TeamAId: 1L,
            TeamBId: 2L,
            Sets: [(10, 6), (8, 10)]);

        Assert.True(match.IsDraw);
        Assert.Null(match.WinnerTeamId);

        var scores = OlympiadScoring.MatchScores([match])[OlympiadSport.BabyFoot]
            .ToDictionary(score => score.TeamId, score => score.Value);

        Assert.Equal(0.5, scores[1L], 3);
        Assert.Equal(0.5, scores[2L], 3);
    }

    [Fact]
    public void Une_rencontre_sans_manche_jouée_ne_compte_pour_personne()
    {
        var scores = OlympiadScoring.MatchScores([PingPong(1L, 2L)]);

        // La rencontre est programmée, pas jouée : la faire compter mettrait tout
        // le monde à égalité avant le premier échange.
        Assert.Empty(scores);
    }

    [Fact]
    public void Chaque_sport_garde_ses_propres_rencontres()
    {
        var scores = OlympiadScoring.MatchScores(
        [
            PingPong(1L, 2L, (21, 15), (21, 17)),
            new OlympiadMatchResult(OlympiadSport.Volley, 2L, 1L, [(25, 20), (25, 22)]),
        ]);

        Assert.Equal(1.0, scores[OlympiadSport.PingPong].Single(score => score.TeamId == 1L).Value, 3);
        Assert.Equal(0.0, scores[OlympiadSport.Volley].Single(score => score.TeamId == 1L).Value, 3);
    }

    [Fact]
    public void Gagner_le_plus_de_rencontres_d_une_épreuve_gagne_l_épreuve()
    {
        var matchScores = OlympiadScoring.MatchScores(
        [
            PingPong(1L, 2L, (21, 15), (21, 17)),
            PingPong(2L, 3L, (21, 15), (21, 17)),
            PingPong(1L, 3L, (21, 15), (21, 17)),
        ]);

        var standings = OlympiadScoring.Standings(teamIds: [1L, 2L, 3L], scoresBySport: matchScores)
            .ToDictionary(standing => standing.TeamId);

        // 1 gagne deux fois, 2 une fois, 3 jamais.
        Assert.Equal(1, standings[1L].Rank);
        Assert.Equal(2, standings[2L].Rank);
        Assert.Equal(3, standings[3L].Rank);
    }

    [Fact]
    public void Le_vainqueur_d_une_rencontre_est_celui_qui_prend_le_plus_de_manches()
    {
        var wonByA = PingPong(1L, 2L, (21, 15), (18, 21), (21, 19));
        var wonByB = PingPong(1L, 2L, (15, 21), (17, 21));
        var notPlayed = PingPong(1L, 2L);

        Assert.Equal(2, wonByA.SetsWonA);
        Assert.Equal(1, wonByA.SetsWonB);
        Assert.Equal(1L, wonByA.WinnerTeamId);
        Assert.Equal(2L, wonByB.WinnerTeamId);
        Assert.False(wonByA.IsDraw);

        // Programmée, pas jouée : ni vainqueur, ni égalité.
        Assert.False(notPlayed.IsPlayed);
        Assert.False(notPlayed.IsDraw);
        Assert.Null(notPlayed.WinnerTeamId);
    }

    [Fact]
    public void Les_équipes_d_une_épreuve_sortent_dans_leur_ordre_d_apparition()
    {
        var scores = OlympiadScoring.MatchScores(
        [
            PingPong(5L, 2L, (21, 15), (21, 17)),
            PingPong(9L, 5L, (21, 15), (21, 17)),
        ])[OlympiadSport.PingPong];

        Assert.Equal([5L, 2L, 9L], scores.Select(score => score.TeamId));
    }

    // ---------------------------------------------------------- FLÉCHETTES

    [Fact]
    public void Les_fléchettes_paient_chaque_joueur_au_nombre_d_adversaires_laissés_derrière()
    {
        // Une partie à quatre : 1er = 4 pts, 2e = 3, 3e = 2, 4e = 1.
        IReadOnlyList<DartsPlacement> placements =
        [
            new(MatchId: 7L, PlayerId: 10L, Rank: 1),
            new(MatchId: 7L, PlayerId: 20L, Rank: 2),
            new(MatchId: 7L, PlayerId: 30L, Rank: 3),
            new(MatchId: 7L, PlayerId: 40L, Rank: 4),
        ];

        var scores = OlympiadScoring.DartsScores(
            placements,
            teamByPlayerId: new Dictionary<long, long> { [10L] = 1L, [30L] = 1L, [20L] = 2L, [40L] = 2L });

        Assert.Equal(6.0, scores[1L], 3);
        Assert.Equal(4.0, scores[2L], 3);
    }

    [Fact]
    public void Plusieurs_parties_s_additionnent()
    {
        IReadOnlyList<DartsPlacement> placements =
        [
            new(MatchId: 1L, PlayerId: 10L, Rank: 1),
            new(MatchId: 1L, PlayerId: 20L, Rank: 2),
            new(MatchId: 2L, PlayerId: 10L, Rank: 2),
            new(MatchId: 2L, PlayerId: 20L, Rank: 1),
        ];

        var scores = OlympiadScoring.DartsScores(
            placements,
            teamByPlayerId: new Dictionary<long, long> { [10L] = 1L, [20L] = 2L });

        // Chacune une victoire (2 pts) et une deuxième place (1 pt) sur deux
        // parties à deux joueurs.
        Assert.Equal(3.0, scores[1L], 3);
        Assert.Equal(3.0, scores[2L], 3);
    }

    [Fact]
    public void Un_joueur_hors_de_toute_équipe_ne_rapporte_rien_mais_compte_comme_adversaire()
    {
        IReadOnlyList<DartsPlacement> placements =
        [
            new(MatchId: 1L, PlayerId: 10L, Rank: 1),
            new(MatchId: 1L, PlayerId: 99L, Rank: 2),
            new(MatchId: 1L, PlayerId: 20L, Rank: 3),
        ];

        var scores = OlympiadScoring.DartsScores(
            placements,
            teamByPlayerId: new Dictionary<long, long> { [10L] = 1L, [20L] = 2L });

        // L'invité occupe bien une place : le vainqueur en tire 3 points, pas 2.
        Assert.Equal(3.0, scores[1L], 3);
        Assert.Equal(1.0, scores[2L], 3);
    }

    [Fact]
    public void Une_place_inconnue_ne_rapporte_rien()
    {
        var scores = OlympiadScoring.DartsScores(
            placements: [new DartsPlacement(MatchId: 1L, PlayerId: 10L, Rank: 0)],
            teamByPlayerId: new Dictionary<long, long> { [10L] = 1L });

        Assert.Empty(scores);
    }

    [Fact]
    public void Une_olympiade_sans_aucun_score_classe_tout_le_monde_premier_à_zéro()
    {
        var standings = OlympiadScoring.Standings(teamIds: [1L, 2L], scoresBySport: Scores());

        Assert.Equal(2, standings.Count);
        Assert.All(standings, standing =>
        {
            Assert.Equal(0, standing.TotalPoints);
            Assert.Equal(1, standing.Rank);
        });
    }
}
