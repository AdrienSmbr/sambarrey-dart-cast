using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// L'olympiade contre une vraie base.
///
/// Deux choses ne se vérifient qu'ici, et pas dans les tests de calcul : l'effacement en cascade
/// (supprimer une olympiade ne doit rien laisser derrière) et la requête des places de fléchettes, qui
/// rattrape en SQL les parties d'avant la v5 de la base, où seul le vainqueur était renseigné.
/// </summary>
public class OlympiadDaoTest : DatabaseTest
{
    /// <summary>Une date fixe : les tests ne doivent pas dépendre du jour où on les lance.</summary>
    private const long Day = 1_755_388_800_000L;

    [Fact]
    public async Task Une_equipe_garde_ses_joueurs_et_son_score()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var olympiadId = await Repository.CreateOlympiadAsync("Olympiade du 15 août", eventDate: Day);

        var teamId = await Repository.AddOlympiadTeamAsync(
            olympiadId: olympiadId,
            name: "Les Bleus",
            colorHex: "#FF2196F3",
            playerIds: [adrien, laura]);
        await Repository.SetOlympiadScoreAsync(teamId, OlympiadSport.PingPong, 21.0);

        var members = await Repository.GetOlympiadMembersAsync(olympiadId);
        Assert.Equal(new HashSet<long> { adrien, laura }, members.Select(member => member.PlayerId).ToHashSet());

        var scores = await Repository.GetOlympiadScoresAsync(olympiadId);
        var score = Assert.Single(scores);
        Assert.Equal(21.0, score.Value, 3);
        Assert.Equal(OlympiadSport.PingPong, score.Sport);
    }

    [Fact]
    public async Task Un_score_efface_est_supprime_pas_stocke_a_zero()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var teamId = await Repository.AddOlympiadTeamAsync(olympiadId, "Équipe", "#FF2196F3", []);

        await Repository.SetOlympiadScoreAsync(teamId, OlympiadSport.Volley, 25.0);
        await Repository.SetOlympiadScoreAsync(teamId, OlympiadSport.Volley, null);

        // Un zéro classerait l'équipe dernière de l'épreuve ; une absence la laisse simplement hors
        // de cette épreuve.
        Assert.Empty(await Repository.GetOlympiadScoresAsync(olympiadId));
    }

    [Fact]
    public async Task Recomposer_une_equipe_remplace_ses_joueurs_au_lieu_d_en_ajouter()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var teamId = await Repository.AddOlympiadTeamAsync(olympiadId, "Équipe", "#FF2196F3", [adrien]);

        await Repository.UpdateOlympiadTeamAsync(teamId, "Équipe renommée", "#FFE53935", [laura]);

        var members = await Repository.GetOlympiadMembersAsync(olympiadId);
        Assert.Equal([laura], members.Select(member => member.PlayerId));

        var team = Assert.Single(await Repository.GetOlympiadTeamsAsync(olympiadId));
        Assert.Equal("Équipe renommée", team.Name);
        Assert.Equal("#FFE53935", team.ColorHex);
    }

    [Fact]
    public async Task Supprimer_une_olympiade_emporte_ses_equipes_et_ses_scores()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var teamId = await Repository.AddOlympiadTeamAsync(olympiadId, "Équipe", "#FF2196F3", [await AddPlayer("Adrien")]);
        await Repository.SetOlympiadScoreAsync(teamId, OlympiadSport.Petanque, 13.0);

        await Repository.DeleteOlympiadAsync(olympiadId);

        Assert.Empty(await Repository.GetOlympiadsAsync());
        Assert.Empty(await Repository.GetOlympiadTeamsAsync(olympiadId));
        Assert.Empty(await Repository.GetOlympiadScoresAsync(olympiadId));
        Assert.Equal(0, Count(Db, DartTables.OlympiadTeamMembers));
    }

    [Fact]
    public async Task Seules_les_parties_retenues_alimentent_l_epreuve_flechettes()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);

        var retained = await CompletedMatch(
            gameType: GameType.X01_501,
            playerIds: [adrien, laura],
            winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 });
        await CompletedMatch(
            gameType: GameType.Cricket,
            playerIds: [adrien, laura],
            winnerId: laura,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [adrien] = 2 });

        await Repository.SetOlympiadDartsMatchAsync(olympiadId, retained, selected: true);

        var placements = await Repository.GetOlympiadDartsPlacementsAsync(olympiadId);
        Assert.Equal(2, placements.Count);
        Assert.All(placements, placement => Assert.Equal(retained, placement.MatchId));
        Assert.Equal(1, placements.Single(placement => placement.PlayerId == adrien).Rank);
        Assert.Equal(2, placements.Single(placement => placement.PlayerId == laura).Rank);
    }

    [Fact]
    public async Task Une_partie_decochee_ne_compte_plus()
    {
        var adrien = await AddPlayer("Adrien");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var matchId = await CompletedMatch(
            gameType: GameType.X01_301,
            playerIds: [adrien],
            winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1 });

        await Repository.SetOlympiadDartsMatchAsync(olympiadId, matchId, selected: true);
        Assert.Single(await Repository.GetOlympiadDartsMatchesAsync(olympiadId));
        await Repository.SetOlympiadDartsMatchAsync(olympiadId, matchId, selected: false);

        Assert.Empty(await Repository.GetOlympiadDartsPlacementsAsync(olympiadId));
        Assert.Empty(await Repository.GetOlympiadDartsMatchesAsync(olympiadId));
    }

    [Fact]
    public async Task Une_partie_close_avant_les_places_finales_credite_quand_meme_son_vainqueur()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);

        // Sans finalRanks : c'est l'état d'une partie enregistrée avant que la base ne connaisse les
        // places, où seul isWinner est renseigné.
        var matchId = await CompletedMatch(gameType: GameType.Killer, playerIds: [adrien, laura], winnerId: adrien);
        await Repository.SetOlympiadDartsMatchAsync(olympiadId, matchId, selected: true);

        var placements = await Repository.GetOlympiadDartsPlacementsAsync(olympiadId);
        Assert.Equal(1, placements.Single(placement => placement.PlayerId == adrien).Rank);
        Assert.Equal(0, placements.Single(placement => placement.PlayerId == laura).Rank);
    }

    // ---------------------------------------------------------- RENCONTRES

    [Fact]
    public async Task Une_rencontre_garde_ses_manches_et_qui_l_a_jouee()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Bleus", "#FF2196F3", [adrien]);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Rouges", "#FFE53935", [laura]);

        await Repository.SaveOlympiadMatchAsync(
            olympiadId: olympiadId,
            matchId: null,
            sport: OlympiadSport.PingPong,
            teamAId: bleus,
            teamBId: rouges,
            // Deux manches gagnées, la troisième pas jouée.
            sets: [(21, 18), (21, 12), (0, 0)],
            teamAPlayerIds: [adrien],
            teamBPlayerIds: [laura]);

        var match = Assert.Single(await Repository.GetOlympiadMatchesAsync(olympiadId));
        Assert.Equal(OlympiadSport.PingPong, match.Sport);
        Assert.Equal(bleus, match.TeamAId);
        Assert.Equal(rouges, match.TeamBId);

        // La manche à 0-0 n'est pas enregistrée : elle n'a pas eu lieu.
        var sets = await Repository.GetOlympiadMatchSetsAsync(olympiadId);
        Assert.Equal(2, sets.Count);
        Assert.Equal([1, 2], sets.Select(set => set.SetIndex));

        var sides = await Repository.GetOlympiadMatchPlayersAsync(olympiadId);
        Assert.Equal([adrien], sides.Where(side => side.IsTeamA).Select(side => side.PlayerId));
        Assert.Equal([laura], sides.Where(side => !side.IsTeamA).Select(side => side.PlayerId));
    }

    [Fact]
    public async Task Corriger_une_rencontre_remplace_ses_manches_au_lieu_d_en_ajouter()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Bleus", "#FF2196F3", []);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Rouges", "#FFE53935", []);

        var matchId = await Repository.SaveOlympiadMatchAsync(
            olympiadId, null, OlympiadSport.BabyFoot, bleus, rouges,
            sets: [(10, 6), (10, 8)],
            teamAPlayerIds: [], teamBPlayerIds: []);
        var corrected = await Repository.SaveOlympiadMatchAsync(
            olympiadId, matchId, OlympiadSport.BabyFoot, bleus, rouges,
            sets: [(6, 10), (8, 10)],
            teamAPlayerIds: [], teamBPlayerIds: []);

        Assert.Equal(matchId, corrected);
        var sets = await Repository.GetOlympiadMatchSetsAsync(olympiadId);
        Assert.Equal(2, sets.Count);
        Assert.Equal([6, 8], sets.OrderBy(set => set.SetIndex).Select(set => set.ScoreA));
        Assert.Single(await Repository.GetOlympiadMatchesAsync(olympiadId));
    }

    [Fact]
    public async Task Supprimer_une_equipe_emporte_ses_rencontres()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Bleus", "#FF2196F3", []);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Rouges", "#FFE53935", []);
        await Repository.SaveOlympiadMatchAsync(
            olympiadId, null, OlympiadSport.Volley, bleus, rouges,
            sets: [(25, 20), (25, 22)],
            teamAPlayerIds: [], teamBPlayerIds: []);

        await Repository.DeleteOlympiadTeamAsync(rouges);

        // Un match contre une équipe qui n'existe plus n'a aucun sens : il part avec.
        Assert.Empty(await Repository.GetOlympiadMatchesAsync(olympiadId));
        Assert.Empty(await Repository.GetOlympiadMatchSetsAsync(olympiadId));
    }

    [Fact]
    public async Task La_date_de_l_evenement_est_distincte_de_la_date_de_creation()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Rétroactive", eventDate: Day);

        var olympiad = await Repository.GetOlympiadAsync(olympiadId);
        Assert.Equal(Day, olympiad?.EventDate);
        Assert.NotEqual(Day, olympiad?.CreatedAt);

        await Repository.UpdateOlympiadAsync(olympiadId, "Rétroactive", eventDate: Day - 86_400_000L);
        Assert.Equal(Day - 86_400_000L, (await Repository.GetOlympiadAsync(olympiadId))?.EventDate);
    }

    // ------------------------------------------------ HORS ANCIENNE SUITE

    [Fact]
    public async Task Les_equipes_se_rangent_dans_l_ordre_de_leur_creation()
    {
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Bleus", "#FF2196F3", []);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Rouges", "#FFE53935", []);
        await Repository.DeleteOlympiadTeamAsync(bleus);
        var verts = await Repository.AddOlympiadTeamAsync(olympiadId, "Verts", "#FF43A047", []);

        var teams = await Repository.GetOlympiadTeamsAsync(olympiadId);
        Assert.Equal([rouges, verts], teams.Select(team => team.Id));
        Assert.Equal([2, 3], teams.Select(team => team.OrderPosition));
    }

    [Fact]
    public async Task Supprimer_une_rencontre_emporte_ses_manches_et_ses_joueurs()
    {
        var adrien = await AddPlayer("Adrien");
        var olympiadId = await Repository.CreateOlympiadAsync("Test", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Bleus", "#FF2196F3", [adrien]);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Rouges", "#FFE53935", []);
        var matchId = await Repository.SaveOlympiadMatchAsync(
            olympiadId, null, OlympiadSport.PingPong, bleus, rouges,
            sets: [(21, 10), (21, 11)],
            teamAPlayerIds: [adrien], teamBPlayerIds: []);

        await Repository.DeleteOlympiadMatchAsync(matchId);

        Assert.Empty(await Repository.GetOlympiadMatchesAsync(olympiadId));
        Assert.Equal(0, Count(Db, DartTables.OlympiadMatchSets));
        Assert.Equal(0, Count(Db, DartTables.OlympiadMatchPlayers));
    }

    [Fact]
    public async Task Les_olympiades_sont_listees_de_la_plus_recente_a_la_plus_ancienne()
    {
        var dao = new Dao.OlympiadDao(Db);
        dao.InsertOlympiad(new OlympiadEntity { Name = "Ancienne", CreatedAt = 1_000, EventDate = 1_000 });
        dao.InsertOlympiad(new OlympiadEntity { Name = "Récente", CreatedAt = 2_000, EventDate = 2_000 });

        var olympiads = await Repository.GetOlympiadsAsync();

        Assert.Equal(["Récente", "Ancienne"], olympiads.Select(olympiad => olympiad.Name));
    }
}
