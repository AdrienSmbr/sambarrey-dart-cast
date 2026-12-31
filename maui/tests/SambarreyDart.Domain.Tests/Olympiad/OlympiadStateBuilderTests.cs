using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Olympiad;

namespace SambarreyDart.Domain.Tests.Olympiad;

/// <summary>
/// L'état de l'écran d'une olympiade, construit à partir des lignes brutes de la base.
/// C'est lui que l'écran affiche et que la télé reçoit : une erreur ici se voit des deux côtés.
/// </summary>
public class OlympiadStateBuilderTests
{
    private static readonly OlympiadEntity Olympiad = new() { Id = 1L, Name = "Olympiade du 15 août", CreatedAt = 1_000L, EventDate = 2_000L };

    private static PlayerEntity Player(long id, string name) => new() { Id = id, Name = name, CreatedAt = 0L };

    private static OlympiadTeamEntity Team(long id, string name, int order, string color = "#FF2196F3") =>
        new() { Id = id, OlympiadId = 1L, Name = name, ColorHex = color, OrderPosition = order };

    private static OlympiadTeamMemberEntity Member(long teamId, long playerId) => new() { TeamId = teamId, PlayerId = playerId };

    private static OlympiadScoreEntity Score(long teamId, OlympiadSport sport, double value) =>
        new() { TeamId = teamId, Sport = sport, Value = value };

    private static OlympiadMatchEntity Match(long id, OlympiadSport sport, long teamA, long teamB, long playedAt = 5_000L) =>
        new() { Id = id, OlympiadId = 1L, Sport = sport, TeamAId = teamA, TeamBId = teamB, PlayedAt = playedAt };

    private static OlympiadMatchSetEntity Set(long matchId, int index, int a, int b) =>
        new() { MatchId = matchId, SetIndex = index, ScoreA = a, ScoreB = b };

    private static OlympiadMatchPlayerEntity Side(long matchId, long playerId, bool isTeamA) =>
        new() { MatchId = matchId, PlayerId = playerId, IsTeamA = isTeamA };

    private static readonly IReadOnlyList<PlayerEntity> Players =
        [Player(10L, "Adrien"), Player(20L, "Bruno"), Player(30L, "Chloé"), Player(40L, "Diane")];

    private static readonly IReadOnlyList<OlympiadTeamEntity> Teams =
        [Team(1L, "Les Bleus", order: 0), Team(2L, "Les Rouges", order: 1, color: "#FFE53935")];

    private static readonly IReadOnlyList<OlympiadTeamMemberEntity> Members =
        [Member(1L, 10L), Member(1L, 30L), Member(2L, 20L), Member(2L, 40L)];

    private static OlympiadUiState Build(
        IReadOnlyList<OlympiadTeamEntity>? teams = null,
        IReadOnlyList<OlympiadTeamMemberEntity>? members = null,
        IReadOnlyList<OlympiadScoreEntity>? scores = null,
        IReadOnlyList<DartsPlacement>? placements = null,
        IReadOnlyList<OlympiadMatchEntity>? matches = null,
        IReadOnlyList<OlympiadMatchSetEntity>? sets = null,
        IReadOnlyList<OlympiadMatchPlayerEntity>? sides = null,
        IReadOnlyList<PlayerEntity>? players = null) =>
        OlympiadStateBuilder.Build(
            Olympiad,
            players ?? Players,
            dartsMatches: [],
            OlympiadData.From(teams ?? Teams, members ?? Members, scores ?? [], placements ?? []),
            OlympiadMatchData.From(matches ?? [], sets ?? [], sides ?? []));

    [Fact]
    public void Un_état_vide_ne_contient_rien_et_ne_plante_pas()
    {
        var state = new OlympiadUiState();

        Assert.Null(state.Olympiad);
        Assert.Empty(state.Teams);
        Assert.Empty(state.Scores);
        Assert.Empty(state.Matches);
        Assert.Empty(state.DartsMatches);
        Assert.Empty(state.AllPlayers);
        Assert.Equal(0, state.ScoredTeamCount(OlympiadSport.Petanque));
        Assert.Empty(state.MatchesOf(OlympiadSport.PingPong));
        Assert.Equal(0, state.SelectedDartsMatchCount);
    }

    [Fact]
    public void Sans_aucun_score_toutes_les_équipes_sont_premières_dans_l_ordre_de_création()
    {
        var state = Build();

        Assert.Same(Olympiad, state.Olympiad);
        Assert.Same(Players, state.AllPlayers);
        Assert.Equal(["Les Bleus", "Les Rouges"], state.Teams.Select(row => row.Team.Name));
        Assert.All(state.Teams, row =>
        {
            Assert.Equal(1, row.Standing.Rank);
            Assert.Equal(0, row.Standing.TotalPoints);
            Assert.Empty(row.Standing.PointsBySport);
        });
        Assert.Empty(state.Scores);
    }

    [Fact]
    public void Chaque_équipe_porte_ses_joueurs_dans_l_ordre_et_sans_les_joueurs_supprimés()
    {
        var state = Build(members: [Member(1L, 30L), Member(1L, 10L), Member(1L, 77L), Member(2L, 20L)]);

        var blues = state.Teams.Single(row => row.Team.Id == 1L);
        var reds = state.Teams.Single(row => row.Team.Id == 2L);

        // 77 n'existe plus dans la liste des joueurs : il disparaît de l'équipe.
        Assert.Equal(["Chloé", "Adrien"], blues.Members.Select(player => player.Name));
        Assert.Equal(["Bruno"], reds.Members.Select(player => player.Name));
    }

    [Fact]
    public void Une_équipe_sans_membre_s_affiche_avec_une_liste_vide()
    {
        var state = Build(members: [Member(1L, 10L)]);

        Assert.Empty(state.Teams.Single(row => row.Team.Id == 2L).Members);
    }

    [Fact]
    public void Le_classement_range_les_équipes_par_place_puis_par_ordre_de_création()
    {
        IReadOnlyList<OlympiadTeamEntity> teams =
            [Team(1L, "Bleus", order: 0), Team(2L, "Rouges", order: 1), Team(3L, "Verts", order: 2)];

        var state = Build(
            teams: teams,
            members: [],
            scores:
            [
                Score(1L, OlympiadSport.Petanque, 5.0),
                Score(2L, OlympiadSport.Petanque, 13.0),
                Score(3L, OlympiadSport.Petanque, 13.0),
            ]);

        // Rouges et Verts à égalité devant : l'ordre de création les départage à l'affichage.
        Assert.Equal(["Rouges", "Verts", "Bleus"], state.Teams.Select(row => row.Team.Name));
        Assert.Equal([1, 1, 3], state.Teams.Select(row => row.Standing.Rank));
        Assert.Equal([3, 3, 1], state.Teams.Select(row => row.Standing.TotalPoints));
        Assert.Equal(13.0, state.Teams[0].Standing.ValueBySport[OlympiadSport.Petanque], 3);
        Assert.Equal(3, state.ScoredTeamCount(OlympiadSport.Petanque));
    }

    [Fact]
    public void Un_score_saisi_pour_une_épreuve_calculée_ou_jouée_en_rencontres_n_est_jamais_lu()
    {
        var state = Build(scores:
        [
            Score(1L, OlympiadSport.Darts, 99.0),
            Score(1L, OlympiadSport.PingPong, 99.0),
            Score(1L, OlympiadSport.Volley, 99.0),
            Score(1L, OlympiadSport.BabyFoot, 99.0),
            Score(1L, OlympiadSport.Petanque, 13.0),
        ]);

        Assert.Equal([OlympiadSport.Petanque], state.Scores.Keys);
        Assert.Equal(1, state.Teams.Single(row => row.Team.Id == 1L).Standing.TotalPoints);
    }

    [Fact]
    public void Les_rencontres_donnent_le_score_de_leur_épreuve_en_victoires()
    {
        var state = Build(
            matches: [Match(100L, OlympiadSport.PingPong, 1L, 2L), Match(101L, OlympiadSport.BabyFoot, 2L, 1L)],
            sets:
            [
                // Rangées à l'envers en base : l'ordre des manches vient de leur index.
                Set(100L, 1, 15, 21), Set(100L, 0, 21, 18), Set(100L, 2, 21, 19),
                Set(101L, 0, 10, 6), Set(101L, 1, 8, 10),
            ],
            sides: [Side(100L, 10L, true), Side(100L, 30L, true), Side(100L, 20L, false), Side(100L, 99L, false)]);

        var pingPong = Assert.Single(state.MatchesOf(OlympiadSport.PingPong));
        Assert.Equal("Les Bleus", pingPong.TeamAName);
        Assert.Equal("Les Rouges", pingPong.TeamBName);
        Assert.Equal("#FF2196F3", pingPong.TeamAColorHex);
        Assert.Equal("#FFE53935", pingPong.TeamBColorHex);
        Assert.Equal([new SetScore(21, 18), new SetScore(15, 21), new SetScore(21, 19)], pingPong.Sets);
        Assert.Equal(2, pingPong.SetsWonA);
        Assert.Equal(1, pingPong.SetsWonB);
        Assert.True(pingPong.IsPlayed);
        Assert.False(pingPong.IsDraw);
        Assert.Equal(["Adrien", "Chloé"], pingPong.TeamAPlayers.Select(player => player.Name));
        // Le joueur 99 a été supprimé depuis : il ne s'affiche plus.
        Assert.Equal(["Bruno"], pingPong.TeamBPlayers.Select(player => player.Name));
        Assert.Equal(5_000L, pingPong.PlayedAt);

        var babyFoot = Assert.Single(state.MatchesOf(OlympiadSport.BabyFoot));
        Assert.True(babyFoot.IsDraw);
        Assert.Empty(babyFoot.TeamAPlayers);

        Assert.Equal(1.0, state.Scores[OlympiadSport.PingPong][1L], 3);
        Assert.Equal(0.0, state.Scores[OlympiadSport.PingPong][2L], 3);
        Assert.Equal(0.5, state.Scores[OlympiadSport.BabyFoot][1L], 3);
        Assert.Equal(0.5, state.Scores[OlympiadSport.BabyFoot][2L], 3);

        var blues = state.Teams[0];
        Assert.Equal(1L, blues.Team.Id);
        Assert.Equal(1, blues.Standing.Rank);
        // Ping-pong gagné (2 pts) + baby-foot partagé (2 pts chacun).
        Assert.Equal(4, blues.Standing.TotalPoints);
        Assert.Equal(3, state.Teams[1].Standing.TotalPoints);
        Assert.Equal(2, state.Teams[1].Standing.Rank);
    }

    [Fact]
    public void Une_rencontre_programmée_s_affiche_mais_ne_compte_pas()
    {
        var state = Build(matches: [Match(100L, OlympiadSport.Volley, 1L, 2L)]);

        var match = Assert.Single(state.Matches);
        Assert.False(match.IsPlayed);
        Assert.False(match.IsDraw);
        Assert.Empty(match.Sets);
        Assert.False(state.Scores.ContainsKey(OlympiadSport.Volley));
        Assert.Equal(0, state.ScoredTeamCount(OlympiadSport.Volley));
    }

    [Fact]
    public void Une_rencontre_dont_une_équipe_a_disparu_ne_s_affiche_plus()
    {
        var state = Build(
            matches: [Match(100L, OlympiadSport.PingPong, 1L, 42L), Match(101L, OlympiadSport.PingPong, 42L, 2L)],
            sets: [Set(100L, 0, 21, 3), Set(101L, 0, 21, 3)]);

        Assert.Empty(state.Matches);
        Assert.Empty(state.Scores);
    }

    [Fact]
    public void Les_fléchettes_se_calculent_depuis_les_places_des_parties_retenues()
    {
        var state = Build(placements:
        [
            new DartsPlacement(7L, 10L, 1),
            new DartsPlacement(7L, 20L, 2),
            new DartsPlacement(7L, 30L, 3),
            new DartsPlacement(7L, 40L, 4),
        ]);

        // Bleus : Adrien 1er (4) + Chloé 3e (2). Rouges : Bruno 2e (3) + Diane 4e (1).
        Assert.Equal(6.0, state.Scores[OlympiadSport.Darts][1L], 3);
        Assert.Equal(4.0, state.Scores[OlympiadSport.Darts][2L], 3);
        Assert.Equal(2, state.ScoredTeamCount(OlympiadSport.Darts));

        Assert.Equal([1L, 2L], state.Teams.Select(row => row.Team.Id));
        Assert.Equal(2, state.Teams[0].Standing.PointsBySport[OlympiadSport.Darts]);
        Assert.Equal(1, state.Teams[1].Standing.PointsBySport[OlympiadSport.Darts]);
    }

    [Fact]
    public void Sans_partie_retenue_l_épreuve_fléchettes_n_a_aucun_score()
    {
        var state = Build(placements: [new DartsPlacement(7L, 10L, 0)]);

        Assert.False(state.Scores.ContainsKey(OlympiadSport.Darts));
    }

    [Fact]
    public void Le_général_additionne_épreuves_saisies_rencontres_et_fléchettes()
    {
        var state = Build(
            scores: [Score(1L, OlympiadSport.Petanque, 7.0), Score(2L, OlympiadSport.Petanque, 13.0)],
            placements: [new DartsPlacement(7L, 10L, 1), new DartsPlacement(7L, 20L, 2)],
            matches: [Match(100L, OlympiadSport.Volley, 1L, 2L)],
            sets: [Set(100L, 0, 25, 20), Set(100L, 1, 25, 22)]);

        var blues = state.Teams.Single(row => row.Team.Id == 1L).Standing;
        var reds = state.Teams.Single(row => row.Team.Id == 2L).Standing;

        // Bleus : pétanque 1 + fléchettes 2 + volley 2. Rouges : pétanque 2 + fléchettes 1 + volley 1.
        Assert.Equal(5, blues.TotalPoints);
        Assert.Equal(4, reds.TotalPoints);
        Assert.Equal(1, blues.Rank);
        Assert.Equal(2, reds.Rank);
        Assert.Equal(1, blues.PointsBySport[OlympiadSport.Petanque]);
        Assert.Equal(2, blues.PointsBySport[OlympiadSport.Darts]);
        Assert.Equal(2, blues.PointsBySport[OlympiadSport.Volley]);
        Assert.Equal(1.0, blues.ValueBySport[OlympiadSport.Volley], 3);
        Assert.Equal(new HashSet<OlympiadSport> { OlympiadSport.Petanque, OlympiadSport.Volley, OlympiadSport.Darts },
            state.Scores.Keys.ToHashSet());
    }

    [Fact]
    public void Le_score_d_une_équipe_étrangère_à_l_olympiade_ne_gonfle_pas_le_barème()
    {
        var state = Build(scores: [Score(1L, OlympiadSport.Petanque, 7.0), Score(99L, OlympiadSport.Petanque, 13.0)]);

        Assert.Equal(1, state.Teams.Single(row => row.Team.Id == 1L).Standing.TotalPoints);
    }

    [Fact]
    public void Les_données_brutes_sont_rangées_par_équipe_et_par_rencontre()
    {
        var data = OlympiadData.From(
            Teams,
            [Member(2L, 20L), Member(1L, 10L), Member(2L, 40L)],
            [Score(1L, OlympiadSport.Petanque, 7.0), Score(1L, OlympiadSport.Petanque, 9.0), Score(2L, OlympiadSport.Darts, 3.0)],
            []);

        Assert.Equal([20L, 40L], data.MembersByTeam[2L]);
        Assert.Equal([10L], data.MembersByTeam[1L]);
        // Deux lignes pour la même équipe : la dernière l'emporte.
        Assert.Equal(9.0, data.ManualScores[OlympiadSport.Petanque][1L], 3);
        Assert.False(data.ManualScores.ContainsKey(OlympiadSport.Darts));

        var matchData = OlympiadMatchData.From(
            [Match(100L, OlympiadSport.PingPong, 1L, 2L)],
            [Set(100L, 0, 21, 3), Set(200L, 0, 1, 2), Set(100L, 1, 21, 4)],
            [Side(100L, 10L, true)]);

        Assert.Equal(2, matchData.SetsByMatch[100L].Count);
        Assert.Single(matchData.SetsByMatch[200L]);
        Assert.Single(matchData.PlayersByMatch[100L]);
        Assert.Empty(OlympiadMatchData.Empty.Matches);
    }
}
