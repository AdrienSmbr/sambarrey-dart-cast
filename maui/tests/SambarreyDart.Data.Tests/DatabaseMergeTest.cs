using System.Text;
using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Data.Schema;
using SambarreyDart.Data.Tests.Support;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// L'import par fusion : la base de l'ancienne tablette arrive après que des parties ont déjà été
/// jouées sur le nouvel appareil.
///
/// Trois promesses, toutes vérifiées ici : rien de ce qui a été joué ici n'est touché, rien de ce qui
/// vient de là-bas n'est perdu ni rattaché au mauvais joueur, et rejouer la même fusion n'ajoute rien.
/// </summary>
public class DatabaseMergeTest : DatabaseTest
{
    private const long Day = 1_755_388_800_000L;

    /// <summary>« L'autre appareil » : une seconde base, avec sa propre numérotation.</summary>
    private readonly DartDatabase _other = DartDatabase.OpenInMemory();
    private readonly DartRepository _otherRepository;

    public DatabaseMergeTest()
    {
        _otherRepository = new DartRepository(_other);
    }

    public override void Dispose()
    {
        _other.Dispose();
        base.Dispose();
    }

    private DatabaseTransfer Transfer => new(Repository);

    private static async Task<MemoryStream> ExportOf(DartRepository repository)
    {
        var file = new MemoryStream();
        var export = await new DatabaseTransfer(repository).ExportAsync(file);
        Assert.IsType<TransferResult.Success>(export);
        file.Position = 0;
        return file;
    }

    private async Task<MergeResult> MergeOther()
    {
        using var file = await ExportOf(_otherRepository);
        return await Transfer.MergeAsync(file);
    }

    /// <summary>Une partie terminée, à une date choisie : la date de création fait partie de ce qui
    /// identifie une partie, les tests ne peuvent pas la laisser au hasard de l'horloge.</summary>
    private static long InsertMatch(
        DartDatabase database, long createdAt, GameType gameType, long winnerId, params long[] playerIds)
    {
        var dao = new MatchDao(database);
        var matchId = dao.InsertMatch(
            new MatchEntity
            {
                GameType = gameType, StartingScore = gameType.IsX01() ? 501 : 0, Status = MatchStatus.Completed,
                WinnerPlayerId = winnerId, CreatedAt = createdAt, EndedAt = createdAt + 600_000,
            });
        dao.InsertMatchPlayers(
            playerIds.Select((playerId, index) => new MatchPlayerEntity
            {
                MatchId = matchId, PlayerId = playerId, OrderPosition = index + 1, IsWinner = playerId == winnerId,
                FinalRank = playerId == winnerId ? 1 : 2, TeamNumber = index + 1,
            }).ToList());
        return matchId;
    }

    private static void InsertThrows(DartDatabase database, long matchId, long playerId, params (int BaseValue, int Multiplier)[] darts)
    {
        var dao = new MatchDao(database);
        for (var index = 0; index < darts.Length; index++)
        {
            dao.InsertThrow(
                new ThrowEntity
                {
                    MatchId = matchId, PlayerId = playerId, TurnIndex = 1, DartIndex = index + 1,
                    BaseValue = darts[index].BaseValue, Multiplier = darts[index].Multiplier, Timestamp = Day + index,
                });
        }
    }

    private static Dictionary<string, long> TableCounts(DartDatabase database) =>
        DartTables.All.ToDictionary(table => table, table => Count(database, table));

    private async Task<long> PlayerId(string name) =>
        (await Repository.GetAllPlayersAsync()).Single(player => player.Name == name).Id;

    // ------------------------------------------------------- CAS NOMINAL

    [Fact]
    public async Task La_fusion_ajoute_joueurs_parties_et_lancers_sous_de_nouveaux_identifiants()
    {
        // Ici : un joueur et une partie, qui occupent déjà les identifiants 1.
        var zoe = await AddPlayer("Zoé");
        var localMatch = InsertMatch(Db, Day + 5_000, GameType.Cricket, zoe, zoe);
        InsertThrows(Db, localMatch, zoe, (20, 3));

        // Là-bas : deux joueurs et une partie, eux aussi numérotés à partir de 1.
        var adrien = await AddPlayer(_other, "Adrien", "#FF112233");
        var laura = await AddPlayer(_other, "Laura");
        var otherMatch = InsertMatch(_other, Day, GameType.X01_501, laura, adrien, laura);
        InsertThrows(_other, otherMatch, adrien, (20, 3), (19, 3), (18, 3));
        InsertThrows(_other, otherMatch, laura, (25, 2));
        Assert.Equal(localMatch, otherMatch);

        var result = await MergeOther();

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((2, 0), (result.PlayersCreated, result.PlayersMatched));
        Assert.Equal((1, 0), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(4, result.ThrowsAdded);

        Assert.Equal(["Adrien", "Laura", "Zoé"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
        var newAdrien = await PlayerId("Adrien");
        var newLaura = await PlayerId("Laura");
        Assert.Equal("#FF112233", (await Repository.GetPlayerByIdAsync(newAdrien))?.AvatarColorHex);

        var matches = await Repository.GetAllMatchesAsync();
        Assert.Equal(2, matches.Count);
        var imported = matches.Single(match => match.Id != localMatch);
        Assert.Equal(GameType.X01_501, imported.GameType);
        Assert.Equal(501, imported.StartingScore);
        Assert.Equal(MatchStatus.Completed, imported.Status);
        Assert.Equal(Day, imported.CreatedAt);
        Assert.Equal(Day + 600_000, imported.EndedAt);
        // Le vainqueur suit son nouveau numéro : là-bas Laura était la n° 2, ici elle est ailleurs.
        Assert.Equal(newLaura, imported.WinnerPlayerId);

        var players = await Repository.GetMatchPlayersAsync(imported.Id);
        Assert.Equal([newAdrien, newLaura], players.Select(player => player.PlayerId));
        Assert.Equal([false, true], players.Select(player => player.IsWinner));
        Assert.Equal([2, 1], players.Select(player => player.FinalRank));
        Assert.Equal([1, 2], players.Select(player => player.TeamNumber));

        // Les lancers gardent leur ordre et leur auteur.
        var throws = await Repository.GetMatchThrowsAsync(imported.Id);
        Assert.Equal([(20, 3), (19, 3), (18, 3), (25, 2)], throws.Select(t => (t.BaseValue, t.Multiplier)));
        Assert.Equal([newAdrien, newAdrien, newAdrien, newLaura], throws.Select(t => t.PlayerId));
        Assert.Equal([Day, Day + 1, Day + 2, Day], throws.Select(t => t.Timestamp));
    }

    [Fact]
    public async Task Les_parties_jouees_ici_entre_temps_sont_conservees_telles_quelles()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var localMatch = await CompletedMatch(
            GameType.KillerCompetitive, [laura, adrien], winnerId: laura,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [adrien] = 2 });
        await PlayTurn(localMatch, laura, 1, [(7, 1), (7, 2), (7, 3)]);
        var inProgress = await Repository.CreateMatchAsync(GameType.X01_301, 301, true, [adrien]);
        await PlayTurn(inProgress, adrien, 1, [(20, 1)]);
        var matchBefore = await Repository.GetMatchByIdAsync(localMatch);
        var playersBefore = await Repository.GetMatchPlayersAsync(localMatch);
        var throwsBefore = await Repository.GetMatchThrowsAsync(localMatch);

        // Là-bas, les mêmes personnes dans un autre ordre, donc sous d'autres numéros.
        var otherLaura = await AddPlayer(_other, "Laura");
        var otherAdrien = await AddPlayer(_other, "Adrien");
        var first = InsertMatch(_other, Day, GameType.X01_501, otherAdrien, otherAdrien, otherLaura);
        var second = InsertMatch(_other, Day + 1, GameType.Cricket, otherLaura, otherLaura, otherAdrien);
        InsertThrows(_other, first, otherAdrien, (20, 3), (20, 3));
        InsertThrows(_other, second, otherLaura, (15, 3));

        var result = await MergeOther();

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((0, 2), (result.PlayersCreated, result.PlayersMatched));
        Assert.Equal(2, result.MatchesAdded);

        // Ce qui a été joué ici n'a pas bougé d'une ligne.
        Assert.Equal(matchBefore, await Repository.GetMatchByIdAsync(localMatch));
        Assert.Equal(playersBefore, await Repository.GetMatchPlayersAsync(localMatch));
        Assert.Equal(throwsBefore, await Repository.GetMatchThrowsAsync(localMatch));
        Assert.Equal([inProgress], (await Repository.GetInProgressMatchesAsync()).Select(match => match.Id));
        Assert.Single(await Repository.GetMatchThrowsAsync(inProgress));

        // Et ce qui vient de là-bas est rattaché aux fiches d'ici.
        Assert.Equal(2, (await Repository.GetAllPlayersAsync()).Count);
        Assert.Equal(4, (await Repository.GetAllMatchesAsync()).Count);
        var cricket = (await Repository.GetAllMatchesAsync()).Single(match => match.GameType == GameType.Cricket);
        Assert.Equal(laura, cricket.WinnerPlayerId);
        Assert.Equal([laura, adrien], (await Repository.GetMatchPlayersAsync(cricket.Id)).Select(player => player.PlayerId));
        Assert.Equal([laura], (await Repository.GetMatchThrowsAsync(cricket.Id)).Select(t => t.PlayerId));
    }

    // ------------------------------------------------------- IDEMPOTENCE

    [Fact]
    public async Task Rejouer_la_meme_fusion_n_ajoute_rien()
    {
        await AddPlayer("Zoé");
        await FillOther();

        var first = await MergeOther();
        var countsAfterFirst = TableCounts(Db);
        var second = await MergeOther();
        var third = await MergeOther();

        Assert.True(first.IsSuccess, first.Message);
        Assert.True(first.MatchesAdded > 0 && first.OlympiadsAdded > 0 && first.TrainingSessionsAdded > 0);

        Assert.True(second.IsSuccess, second.Message);
        Assert.Equal(0, second.PlayersCreated);
        Assert.Equal(first.PlayersCreated + first.PlayersMatched, second.PlayersMatched);
        Assert.Equal((0, first.MatchesAdded), (second.MatchesAdded, second.MatchesSkipped));
        Assert.Equal(0, second.ThrowsAdded);
        Assert.Equal((0, first.OlympiadsAdded), (second.OlympiadsAdded, second.OlympiadsSkipped));
        Assert.Equal((0, first.TrainingSessionsAdded), (second.TrainingSessionsAdded, second.TrainingSessionsSkipped));
        Assert.Equal(second, third);
        Assert.Equal(countsAfterFirst, TableCounts(Db));
    }

    [Fact]
    public async Task Fusionner_dans_une_base_vide_puis_dans_l_autre_sens_ne_duplique_rien()
    {
        await FillOther();
        var counts = TableCounts(_other);

        // Là-bas vers ici (vide) : tout arrive.
        Assert.True((await MergeOther()).IsSuccess);
        Assert.Equal(counts, TableCounts(Db));

        // Puis ici vers là-bas : tout y est déjà.
        using var file = await ExportOf(Repository);
        var back = await new DatabaseTransfer(_otherRepository).MergeAsync(file);

        Assert.True(back.IsSuccess, back.Message);
        Assert.Equal((0, 0, 0, 0), (back.PlayersCreated, back.MatchesAdded, back.OlympiadsAdded, back.TrainingSessionsAdded));
        Assert.Equal(counts, TableCounts(_other));
    }

    [Fact]
    public async Task Une_seconde_fusion_n_apporte_que_ce_qui_est_nouveau_la_bas()
    {
        var adrien = await AddPlayer(_other, "Adrien");
        var first = InsertMatch(_other, Day, GameType.X01_501, adrien, adrien);
        InsertThrows(_other, first, adrien, (20, 3));
        await MergeOther();

        // Là-bas on continue à jouer, et un nouveau joueur arrive.
        var laura = await AddPlayer(_other, "Laura");
        var second = InsertMatch(_other, Day + 10, GameType.X01_501, laura, adrien, laura);
        InsertThrows(_other, second, laura, (19, 3), (19, 3));

        var result = await MergeOther();

        Assert.Equal((1, 1), (result.PlayersCreated, result.PlayersMatched));
        Assert.Equal((1, 1), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(2, result.ThrowsAdded);
        Assert.Equal(2, (await Repository.GetAllMatchesAsync()).Count);
        Assert.Equal(3, Count(Db, DartTables.Throws));
    }

    /// <summary>
    /// Même date, même mode, mêmes joueurs : c'est la même partie. Un seul de ces trois points
    /// change, et c'en est une autre.
    /// </summary>
    [Fact]
    public async Task Une_partie_n_est_la_meme_qu_a_date_mode_et_joueurs_egaux()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        InsertMatch(Db, Day, GameType.X01_501, adrien, adrien, laura);

        var otherAdrien = await AddPlayer(_other, "Adrien");
        var otherLaura = await AddPlayer(_other, "Laura");
        var otherZoe = await AddPlayer(_other, "Zoé");
        // La même, joueurs cités dans un autre ordre.
        InsertMatch(_other, Day, GameType.X01_501, otherAdrien, otherLaura, otherAdrien);
        // Autre date, autre mode, autres joueurs.
        InsertMatch(_other, Day + 1, GameType.X01_501, otherAdrien, otherAdrien, otherLaura);
        InsertMatch(_other, Day, GameType.X01_301, otherAdrien, otherAdrien, otherLaura);
        InsertMatch(_other, Day, GameType.X01_501, otherAdrien, otherAdrien, otherLaura, otherZoe);
        InsertMatch(_other, Day, GameType.X01_501, otherAdrien, otherAdrien);

        var result = await MergeOther();

        Assert.Equal((4, 1), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(5, (await Repository.GetAllMatchesAsync()).Count);
    }

    /// <summary>Adrien et Laura, trois parties avec leurs lancers. Laura gagne la première.</summary>
    private static async Task<(long Adrien, long Laura)> FillThreeGames(DartDatabase database)
    {
        var adrien = await AddPlayer(database, "Adrien");
        var laura = await AddPlayer(database, "Laura");
        for (var index = 0; index < 3; index++)
        {
            var matchId = InsertMatch(database, Day + index, GameType.X01_501, index == 0 ? laura : adrien, adrien, laura);
            InsertThrows(database, matchId, adrien, (20, 3), (index + 1, 1));
            InsertThrows(database, matchId, laura, (19, 3), (index + 5, 1));
        }
        return (adrien, laura);
    }

    [Fact]
    public async Task Un_joueur_supprime_retrouve_ses_parties_sans_les_dupliquer()
    {
        var (adrien, laura) = await FillThreeGames(Db);
        using var backup = await ExportOf(Repository);
        await Repository.DeletePlayerAsync((await Repository.GetPlayerByIdAsync(laura))!);
        await Repository.DeleteMatchAsync((await Repository.GetAllMatchesAsync()).Single(match => match.CreatedAt == Day + 2).Id);

        var result = await Transfer.MergeAsync(backup);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((1, 1), (result.PlayersCreated, result.PlayersMatched));
        // Seule la partie supprimée est ajoutée ; dans les deux autres, Laura et ses lancers reviennent.
        Assert.Equal((1, 2), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(8, result.ThrowsAdded);
        Assert.Equal((3, 6, 12), (Count(Db, DartTables.Matches), Count(Db, DartTables.MatchPlayers), Count(Db, DartTables.Throws)));
        var newLaura = await PlayerId("Laura");
        var first = (await Repository.GetAllMatchesAsync()).Single(match => match.CreatedAt == Day);
        Assert.Equal(newLaura, first.WinnerPlayerId);
        Assert.Equal([adrien, newLaura], (await Repository.GetMatchPlayersAsync(first.Id)).Select(player => player.PlayerId));
        Assert.Equal([(20, adrien), (1, adrien), (19, newLaura), (5, newLaura)],
            (await Repository.GetMatchThrowsAsync(first.Id)).Select(dart => ((long)dart.BaseValue, dart.PlayerId)));

        backup.Position = 0;
        var again = await Transfer.MergeAsync(backup);
        Assert.Equal((0, 0, 3, 0), (again.PlayersCreated, again.MatchesAdded, again.MatchesSkipped, again.ThrowsAdded));
    }

    [Fact]
    public async Task Le_fichier_d_avant_ou_l_un_des_joueurs_manque_n_ajoute_rien()
    {
        // Le fichier vient d'un appareil où Laura a été supprimée ; ici tout est encore là.
        await FillThreeGames(Db);
        var (_, otherLaura) = await FillThreeGames(_other);
        await _otherRepository.DeletePlayerAsync((await _otherRepository.GetPlayerByIdAsync(otherLaura))!);
        var before = TableCounts(Db);

        var result = await MergeOther();

        Assert.Equal((0, 3), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(before, TableCounts(Db));
    }

    [Fact]
    public async Task Un_joueur_renomme_ici_reste_le_meme()
    {
        var (_, laura) = await FillThreeGames(Db);
        var (_, otherLaura) = await FillThreeGames(_other);
        await Repository.UpdatePlayerAsync((await Repository.GetPlayerByIdAsync(laura))! with { Name = "Lolo" });
        // Là-bas, Laura a rejoué depuis.
        var extra = InsertMatch(_other, Day + 50, GameType.Cricket, otherLaura, otherLaura);
        InsertThrows(_other, extra, otherLaura, (20, 1));

        var result = await MergeOther();

        Assert.Equal((0, 2), (result.PlayersCreated, result.PlayersMatched));
        Assert.Equal((1, 3), (result.MatchesAdded, result.MatchesSkipped));
        Assert.Equal(["Adrien", "Lolo"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name).Order());
        Assert.Equal(laura, (await Repository.GetAllMatchesAsync()).Single(match => match.GameType == GameType.Cricket).WinnerPlayerId);
    }

    /// <summary>Deux Clara : supprimer la première ne doit pas donner ses parties à la seconde.</summary>
    [Fact]
    public async Task De_deux_homonymes_seul_celui_qui_a_ete_supprime_revient()
    {
        var first = await AddPlayer("Clara", "#FF000001");
        var second = await AddPlayer("Clara", "#FF000002");
        var ofFirst = InsertMatch(Db, Day, GameType.X01_501, first, first);
        InsertThrows(Db, ofFirst, first, (20, 1));
        var ofSecond = InsertMatch(Db, Day + 1, GameType.X01_501, second, second);
        InsertThrows(Db, ofSecond, second, (19, 1));
        using var backup = await ExportOf(Repository);
        await Repository.DeletePlayerAsync((await Repository.GetPlayerByIdAsync(first))!);

        var result = await Transfer.MergeAsync(backup);

        Assert.Equal((1, 1, 0, 2), (result.PlayersCreated, result.PlayersMatched, result.MatchesAdded, result.MatchesSkipped));
        var returned = (await Repository.GetAllPlayersAsync()).Single(player => player.Id != second);
        Assert.Equal("#FF000001", returned.AvatarColorHex);
        Assert.Equal([returned.Id], (await Repository.GetMatchPlayersAsync(ofFirst)).Select(player => player.PlayerId));
        Assert.Equal([second], (await Repository.GetMatchPlayersAsync(ofSecond)).Select(player => player.PlayerId));
    }

    [Fact]
    public async Task Deux_parties_creees_au_meme_instant_ne_sont_pas_confondues()
    {
        var adrien = await AddPlayer("Adrien");
        InsertThrows(Db, InsertMatch(Db, Day, GameType.X01_501, adrien, adrien), adrien, (20, 3));
        var otherAdrien = await AddPlayer(_other, "Adrien");
        var otherZoe = await AddPlayer(_other, "Zoé");
        InsertThrows(_other, InsertMatch(_other, Day, GameType.X01_501, otherZoe, otherAdrien, otherZoe), otherZoe, (7, 1));

        var result = await MergeOther();

        Assert.Equal((1, 0), (result.MatchesAdded, result.MatchesSkipped));
    }

    // ---------------------------------------------- RAPPROCHEMENT DES JOUEURS

    [Theory]
    [InlineData("Éloïse", "eloise")]
    [InlineData("  Jean  Pierre ", "jeanpierre")]
    [InlineData("ADRIEN", "adrien")]
    [InlineData("Zoé\u00A0B.", "zoeb.")]
    [InlineData("Eloi\u0308se", "eloise")]
    [InlineData("", "")]
    public void Un_nom_se_compare_sans_casse_sans_accents_et_sans_espaces(string name, string expected)
    {
        Assert.Equal(expected, PlayerNames.Normalize(name));
    }

    [Fact]
    public async Task Les_joueurs_sont_rapproches_par_leur_nom_malgre_la_casse_les_accents_et_les_espaces()
    {
        var eloise = await AddPlayer("Éloïse", "#FF000001");
        var jeanPierre = await AddPlayer("Jean-Pierre", "#FF000002");
        var adrien = await AddPlayer("Adrien", "#FF000003");

        var otherEloise = await AddPlayer(_other, "eloise", "#FFAAAAAA");
        var otherJeanPierre = await AddPlayer(_other, " JEAN-PIERRE ", "#FFBBBBBB");
        var otherLaura = await AddPlayer(_other, "Laura", "#FFCCCCCC");
        // « Adri » n'est pas « Adrien » : pas de rapprochement approximatif.
        var otherAdri = await AddPlayer(_other, "Adri", "#FFDDDDDD");
        var matchId = InsertMatch(_other, Day, GameType.Cricket, otherJeanPierre, otherEloise, otherJeanPierre, otherLaura, otherAdri);
        InsertThrows(_other, matchId, otherEloise, (20, 1));

        var result = await MergeOther();

        Assert.Equal((2, 2), (result.PlayersCreated, result.PlayersMatched));
        var players = await Repository.GetAllPlayersAsync();
        Assert.Equal(["Adri", "Adrien", "Jean-Pierre", "Laura", "Éloïse"], players.Select(player => player.Name).Order(StringComparer.Ordinal));
        // La fiche d'ici fait foi : ni le nom ni la couleur ne sont remplacés.
        Assert.Equal("#FF000001", (await Repository.GetPlayerByIdAsync(eloise))?.AvatarColorHex);

        var imported = Assert.Single(await Repository.GetAllMatchesAsync());
        Assert.Equal(jeanPierre, imported.WinnerPlayerId);
        var matchPlayers = (await Repository.GetMatchPlayersAsync(imported.Id)).Select(player => player.PlayerId).ToList();
        Assert.Equal([eloise, jeanPierre, await PlayerId("Laura"), await PlayerId("Adri")], matchPlayers);
        Assert.DoesNotContain(adrien, matchPlayers);
        Assert.Equal([eloise], (await Repository.GetMatchThrowsAsync(imported.Id)).Select(t => t.PlayerId));
    }

    [Fact]
    public async Task L_annonce_vocale_de_l_autre_appareil_complete_la_fiche_qui_n_en_a_pas()
    {
        var adrien = await Repository.InsertPlayerAsync("Adrien", "#FFFF6D00");
        var laura = await Repository.InsertPlayerAsync("Laura", "#FF2196F3", turnAnnouncement: "À toi Laura");
        new PlayerDao(_other).InsertPlayer(new PlayerEntity { Name = "Adrien", TurnAnnouncement = "Au tour du champion" });
        new PlayerDao(_other).InsertPlayer(new PlayerEntity { Name = "Laura", TurnAnnouncement = "Ancienne phrase" });

        await MergeOther();

        Assert.Equal("Au tour du champion", (await Repository.GetPlayerByIdAsync(adrien))?.TurnAnnouncement);
        // Celle qui existe ici n'est pas écrasée.
        Assert.Equal("À toi Laura", (await Repository.GetPlayerByIdAsync(laura))?.TurnAnnouncement);
    }

    /// <summary>
    /// Deux fiches de même nom là-bas restent deux joueurs ici (ils ont pu jouer l'un contre l'autre),
    /// et rejouer la fusion retombe sur les mêmes deux fiches.
    /// </summary>
    [Fact]
    public async Task Deux_homonymes_restent_deux_joueurs_et_ne_se_multiplient_pas()
    {
        var first = await AddPlayer(_other, "Léa");
        var second = await AddPlayer(_other, "Lea");
        var matchId = InsertMatch(_other, Day, GameType.X01_501, second, first, second);
        InsertThrows(_other, matchId, first, (20, 1));
        InsertThrows(_other, matchId, second, (19, 1));

        var result = await MergeOther();
        var again = await MergeOther();

        Assert.Equal((2, 0), (result.PlayersCreated, result.PlayersMatched));
        Assert.Equal((0, 2), (again.PlayersCreated, again.PlayersMatched));
        Assert.Equal((0, 1), (again.MatchesAdded, again.MatchesSkipped));
        Assert.Equal(["Léa", "Lea"], (await Repository.GetAllPlayersAsync()).OrderBy(player => player.Id).Select(player => player.Name));
        var imported = Assert.Single(await Repository.GetAllMatchesAsync());
        Assert.Equal(2, (await Repository.GetMatchPlayersAsync(imported.Id)).Select(player => player.PlayerId).Distinct().Count());
        Assert.Equal(await PlayerId("Lea"), imported.WinnerPlayerId);
    }

    // ----------------------------------------------- OLYMPIADE, ENTRAÎNEMENT

    /// <summary>Remplit l'autre appareil de tout ce qu'une base peut contenir.</summary>
    private async Task<(long Adrien, long Laura, long DartsMatch, long Olympiad)> FillOther()
    {
        // Des numéros qui ne tombent pas juste : là-bas on a créé puis supprimé des fiches.
        var deleted = await AddPlayer(_other, "Supprimé");
        var adrien = await AddPlayer(_other, "Adrien");
        var laura = await AddPlayer(_other, "Laura");
        new PlayerDao(_other).DeletePlayer(new PlayerEntity { Id = deleted });
        Assert.Equal(1, deleted);

        var dartsMatch = InsertMatch(_other, Day, GameType.X01_301, adrien, adrien, laura);
        InsertThrows(_other, dartsMatch, adrien, (20, 3), (19, 1), (5, 2));
        var otherMatch = InsertMatch(_other, Day + 1_000, GameType.Killer, laura, laura, adrien);
        InsertThrows(_other, otherMatch, laura, (12, 2));

        var olympiadDao = new OlympiadDao(_other);
        var olympiad = olympiadDao.InsertOlympiad(new OlympiadEntity { Name = "Olympiade du 15 août", CreatedAt = Day, EventDate = Day - 86_400_000 });
        var bleus = await _otherRepository.AddOlympiadTeamAsync(olympiad, "Les Bleus", "#FF2196F3", [adrien]);
        var rouges = await _otherRepository.AddOlympiadTeamAsync(olympiad, "Les Rouges", "#FFE53935", [laura]);
        await _otherRepository.SetOlympiadScoreAsync(bleus, OlympiadSport.Petanque, 13.0);
        await _otherRepository.SetOlympiadScoreAsync(rouges, OlympiadSport.Petanque, 9.5);
        await _otherRepository.SaveOlympiadMatchAsync(
            olympiad, null, OlympiadSport.PingPong, bleus, rouges,
            sets: [(21, 18), (15, 21), (21, 12)], teamAPlayerIds: [adrien], teamBPlayerIds: [laura]);
        await _otherRepository.SetOlympiadDartsMatchAsync(olympiad, dartsMatch, selected: true);

        var trainingDao = new TrainingDao(_other);
        trainingDao.InsertSession(
            new TrainingSessionEntity
            {
                PlayerId = adrien, Kind = TrainingKind.SkillTest, StartedAt = Day, EndedAt = Day + 60_000,
                Score = 450, DartsThrown = 30, PointsScored = 450, Hits = 4, Attempts = 20,
            });
        trainingDao.InsertSession(new TrainingSessionEntity { PlayerId = laura, Kind = TrainingKind.Bobs27, StartedAt = Day + 5, EndedAt = null });
        return (adrien, laura, dartsMatch, olympiad);
    }

    [Fact]
    public async Task L_olympiade_suit_avec_ses_equipes_ses_scores_ses_rencontres_et_ses_parties_retenues()
    {
        // Ici, de quoi décaler tous les numéros : un joueur, une partie, une olympiade et son équipe.
        var zoe = await AddPlayer("Zoé");
        InsertMatch(Db, Day + 9_000, GameType.Cricket, zoe, zoe);
        var localOlympiad = await Repository.CreateOlympiadAsync("Olympiade d'hiver", Day);
        await Repository.AddOlympiadTeamAsync(localOlympiad, "Les Verts", "#FF43A047", [zoe]);
        await FillOther();

        var result = await MergeOther();

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((1, 0), (result.OlympiadsAdded, result.OlympiadsSkipped));
        var adrien = await PlayerId("Adrien");
        var laura = await PlayerId("Laura");

        var olympiad = (await Repository.GetOlympiadsAsync()).Single(o => o.Name == "Olympiade du 15 août");
        Assert.NotEqual(localOlympiad, olympiad.Id);
        Assert.Equal(Day, olympiad.CreatedAt);
        Assert.Equal(Day - 86_400_000, olympiad.EventDate);

        var teams = await Repository.GetOlympiadTeamsAsync(olympiad.Id);
        Assert.Equal(["Les Bleus", "Les Rouges"], teams.Select(team => team.Name));
        Assert.Equal(["#FF2196F3", "#FFE53935"], teams.Select(team => team.ColorHex));
        var bleus = teams[0].Id;
        var rouges = teams[1].Id;

        var members = await Repository.GetOlympiadMembersAsync(olympiad.Id);
        Assert.Equal([(bleus, adrien), (rouges, laura)], members.OrderBy(member => member.TeamId).Select(member => (member.TeamId, member.PlayerId)));

        var scores = await Repository.GetOlympiadScoresAsync(olympiad.Id);
        Assert.Equal([(bleus, 13.0), (rouges, 9.5)], scores.OrderBy(score => score.TeamId).Select(score => (score.TeamId, score.Value)));
        Assert.All(scores, score => Assert.Equal(OlympiadSport.Petanque, score.Sport));

        var match = Assert.Single(await Repository.GetOlympiadMatchesAsync(olympiad.Id));
        Assert.Equal((OlympiadSport.PingPong, bleus, rouges), (match.Sport, match.TeamAId, match.TeamBId));
        Assert.Equal(
            [(1, 21, 18), (2, 15, 21), (3, 21, 12)],
            (await Repository.GetOlympiadMatchSetsAsync(olympiad.Id)).Select(set => (set.SetIndex, set.ScoreA, set.ScoreB)));
        Assert.All(await Repository.GetOlympiadMatchSetsAsync(olympiad.Id), set => Assert.Equal(match.Id, set.MatchId));
        Assert.Equal(
            [(adrien, true), (laura, false)],
            (await Repository.GetOlympiadMatchPlayersAsync(olympiad.Id)).OrderByDescending(side => side.IsTeamA).Select(side => (side.PlayerId, side.IsTeamA)));

        // La partie retenue est bien la 301 importée, sous son nouveau numéro : c'est ce qui fait
        // que l'épreuve fléchettes retrouve ses places.
        var imported301 = (await Repository.GetAllMatchesAsync()).Single(m => m.GameType == GameType.X01_301);
        Assert.Equal([imported301.Id], (await Repository.GetOlympiadDartsMatchesAsync(olympiad.Id)).Select(link => link.MatchId));
        var placements = await Repository.GetOlympiadDartsPlacementsAsync(olympiad.Id);
        Assert.Equal(1, placements.Single(placement => placement.PlayerId == adrien).Rank);
        Assert.Equal(2, placements.Single(placement => placement.PlayerId == laura).Rank);

        // L'olympiade d'ici n'a rien reçu ni rien perdu.
        Assert.Equal(["Les Verts"], (await Repository.GetOlympiadTeamsAsync(localOlympiad)).Select(team => team.Name));
        Assert.Empty(await Repository.GetOlympiadMatchesAsync(localOlympiad));
    }

    /// <summary>
    /// Une olympiade créée là-bas après une première fusion retient une partie déjà importée : le
    /// lien doit se faire sur la partie déjà présente ici, pas se perdre.
    /// </summary>
    [Fact]
    public async Task Une_olympiade_importee_plus_tard_se_rattache_aux_parties_deja_presentes()
    {
        var adrien = await AddPlayer(_other, "Adrien");
        var matchId = InsertMatch(_other, Day, GameType.X01_501, adrien, adrien);
        await MergeOther();
        var importedMatch = Assert.Single(await Repository.GetAllMatchesAsync());

        var olympiad = new OlympiadDao(_other).InsertOlympiad(new OlympiadEntity { Name = "Plus tard", CreatedAt = Day + 1, EventDate = Day + 1 });
        await _otherRepository.SetOlympiadDartsMatchAsync(olympiad, matchId, selected: true);

        var result = await MergeOther();

        Assert.Equal((0, 1, 1), (result.MatchesAdded, result.MatchesSkipped, result.OlympiadsAdded));
        var imported = Assert.Single(await Repository.GetOlympiadsAsync());
        Assert.Equal([importedMatch.Id], (await Repository.GetOlympiadDartsMatchesAsync(imported.Id)).Select(link => link.MatchId));
    }

    [Fact]
    public async Task Les_seances_d_entrainement_suivent_leur_joueur()
    {
        var localAdrien = await AddPlayer("Adrien");
        var localSession = await Repository.StartTrainingSessionAsync(localAdrien, TrainingKind.Checkout);
        await Repository.FinishTrainingSessionAsync(localSession, 3, 9, 100, 3, 5);
        await FillOther();

        var result = await MergeOther();

        Assert.Equal((2, 0), (result.TrainingSessionsAdded, result.TrainingSessionsSkipped));
        var sessions = await Repository.GetTrainingSessionsAsync(localAdrien);
        Assert.Equal(2, sessions.Count);
        var skillTest = sessions.Single(session => session.Kind == TrainingKind.SkillTest);
        Assert.Equal((Day, Day + 60_000, 450, 30, 450, 4, 20),
            (skillTest.StartedAt, skillTest.EndedAt, skillTest.Score, skillTest.DartsThrown, skillTest.PointsScored, skillTest.Hits, skillTest.Attempts));
        // La séance abandonnée de Laura suit aussi, toujours abandonnée.
        Assert.Empty(await Repository.GetTrainingSessionsAsync(await PlayerId("Laura")));
        Assert.Equal(3, Count(Db, DartTables.TrainingSessions));
    }

    // ------------------------------------------------- FORMATS DE LA SOURCE

    /// <summary>Le fichier SQLite de l'ancienne tablette, tel que Room le laisse.</summary>
    private static void WriteRoomFile(string path, int version, Action<SqliteConnection> fill)
    {
        using var room = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        room.Open();
        DartSchema.CreateLegacy(room, version);
        DartSchema.Execute(room, "CREATE TABLE room_master_table (id INTEGER PRIMARY KEY,identity_hash TEXT)");
        DartSchema.Execute(room, "INSERT INTO room_master_table (id, identity_hash) VALUES (42, 'abc')");
        DartSchema.Execute(room, "CREATE TABLE android_metadata (locale TEXT)");
        fill(room);
        DartSchema.Execute(room, $"PRAGMA user_version = {version}");
    }

    [Fact]
    public async Task Le_fichier_SQLite_brut_de_l_ancienne_app_se_fusionne_par_chemin_ou_par_flux()
    {
        var zoe = await AddPlayer("Zoé");
        InsertMatch(Db, Day + 5_000, GameType.Cricket, zoe, zoe);

        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        WriteRoomFile(path, 9, room =>
        {
            DartSchema.Execute(room, "INSERT INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (1, 'Adrien', '#FFFF6D00', 1, NULL), (2, 'zoe', '#FF2196F3', 2, NULL)");
            DartSchema.Execute(room, $"INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'KILLER_COMPETITIVE_TEAM', 0, 1, 'COMPLETED', 2, {Day}, {Day + 1})");
            DartSchema.Execute(room, "INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (1, 1, 1, 0, 0, 5, 1, 2, 0, 1), (1, 2, 2, 0, 1, 17, 2, 1, 1, 0)");
            DartSchema.Execute(room, "INSERT INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (10, 1, 2, 1, 1, 1, 5, 3, 0, 7), (11, 1, 2, 1, 1, 2, 5, 2, 0, 8)");
        });
        var bytesBefore = await File.ReadAllBytesAsync(path);

        var byPath = await Transfer.MergeAsync(path);
        await using var stream = File.OpenRead(path);
        var byStream = await Transfer.MergeAsync(stream);

        Assert.True(byPath.IsSuccess, byPath.Message);
        Assert.Equal((1, 1, 1, 0, 2), (byPath.PlayersCreated, byPath.PlayersMatched, byPath.MatchesAdded, byPath.MatchesSkipped, byPath.ThrowsAdded));
        Assert.True(byStream.IsSuccess, byStream.Message);
        Assert.Equal((0, 2, 0, 1, 0), (byStream.PlayersCreated, byStream.PlayersMatched, byStream.MatchesAdded, byStream.MatchesSkipped, byStream.ThrowsAdded));

        var imported = (await Repository.GetAllMatchesAsync()).Single(match => match.GameType == GameType.KillerCompetitiveTeam);
        Assert.Equal(zoe, imported.WinnerPlayerId);
        var players = await Repository.GetMatchPlayersAsync(imported.Id);
        Assert.Equal([5, 17], players.Select(player => player.KillerTargetNumber));
        Assert.Equal([true, false], players.Select(player => player.WasEliminated));
        Assert.Equal([0, 1], players.Select(player => player.KillerEliminations));
        Assert.Equal([zoe, zoe], (await Repository.GetMatchThrowsAsync(imported.Id)).Select(t => t.PlayerId));
        // Le fichier d'origine n'a pas été touché : on travaille sur une copie.
        Assert.Equal(bytesBefore, await File.ReadAllBytesAsync(path));
        // Les tables de service de Room ne passent pas dans la base de l'app.
        Assert.False(DartSchema.HasTable(Db.Connection, "room_master_table"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public async Task Une_base_Room_plus_ancienne_est_migree_avant_fusion_sans_etre_modifiee(int version)
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        WriteRoomFile(path, version, room =>
        {
            DartSchema.Execute(room, "INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (3, 'Adrien', '#FFFF6D00', 1), (4, 'Laura', '#FF2196F3', 2)");
            DartSchema.Execute(room, $"INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (7, 'X01_501', 501, 1, 'COMPLETED', 4, {Day}, NULL)");
            DartSchema.Execute(room, "INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner) VALUES (7, 3, 1, 0, 0), (7, 4, 2, 0, 1)");
            DartSchema.Execute(room, "INSERT INTO throws (matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (7, 4, 1, 1, 1, 20, 2, 0, 5)");
            if (version >= 7)
            {
                DartSchema.Execute(room, $"INSERT INTO olympiads (id, name, createdAt) VALUES (1, 'Ancienne', {Day})");
            }
        });
        var bytesBefore = await File.ReadAllBytesAsync(path);

        var result = await Transfer.MergeAsync(path);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((2, 1, 1), (result.PlayersCreated, result.MatchesAdded, result.ThrowsAdded));
        Assert.Equal(bytesBefore, await File.ReadAllBytesAsync(path));

        var laura = await PlayerId("Laura");
        var match = Assert.Single(await Repository.GetAllMatchesAsync());
        Assert.Equal(laura, match.WinnerPlayerId);
        var players = await Repository.GetMatchPlayersAsync(match.Id);
        Assert.Equal([false, true], players.Select(player => player.IsWinner));
        // Avant la v6 de la base, la place du vainqueur n'existait pas : la migration la lui rend.
        Assert.Equal(version < 6 ? [0, 1] : [0, 0], players.Select(player => player.FinalRank));
        if (version == 7)
        {
            // Avant la v8, l'olympiade n'avait pas de date d'événement : elle reprend sa date de création.
            Assert.Equal(Day, Assert.Single(await Repository.GetOlympiadsAsync()).EventDate);
        }
    }

    /// <summary>
    /// Un export fait par une version plus ancienne de l'app ne cite pas les colonnes arrivées après
    /// lui. Il doit se fusionner quand même, avec les valeurs par défaut des migrations.
    /// </summary>
    [Fact]
    public async Task Une_sauvegarde_SQL_d_une_ancienne_version_se_fusionne()
    {
        var export =
            $"""
            -- Sambarrey Dart - sauvegarde SQL
            -- Table : players
            INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt) VALUES (1, 'Adrien', '#FFFF6D00', 1);
            -- Table : matches
            INSERT OR REPLACE INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'KILLER', 0, 1, 'COMPLETED', 1, {Day}, NULL);
            -- Table : match_players
            INSERT OR REPLACE INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber) VALUES (1, 1, 1, 0, 1, 12);
            -- Table : throws
            INSERT OR REPLACE INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (1, 1, 1, 1, 1, 1, 12, 2, 0, 5);
            -- Table : olympiads
            INSERT OR REPLACE INTO olympiads (id, name, createdAt) VALUES (1, 'Ancienne', {Day});
            DROP TABLE players;
            """;

        var result = await Transfer.MergeAsync(new MemoryStream(Encoding.UTF8.GetBytes(export)));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((1, 1, 1, 1), (result.PlayersCreated, result.MatchesAdded, result.ThrowsAdded, result.OlympiadsAdded));
        var match = Assert.Single(await Repository.GetAllMatchesAsync());
        var player = Assert.Single(await Repository.GetMatchPlayersAsync(match.Id));
        Assert.Equal((12, 0, 0, false), (player.KillerTargetNumber, player.TeamNumber, player.KillerEliminations, player.WasEliminated));
        Assert.Equal(Day, Assert.Single(await Repository.GetOlympiadsAsync()).EventDate);
    }

    /// <summary>Une ligne qui pointe vers un joueur disparu n'empêche pas le reste d'arriver.</summary>
    [Fact]
    public async Task Les_lignes_orphelines_de_la_source_sont_laissees_sans_faire_echouer_la_fusion()
    {
        var export =
            $"""
            INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (1, 'Adrien', '#FFFF6D00', 1, NULL);
            INSERT OR REPLACE INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'CRICKET', 0, 1, 'COMPLETED', 99, {Day}, NULL);
            INSERT OR REPLACE INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (1, 1, 1, 0, 0, 0, 0, 2, 0, 0);
            INSERT OR REPLACE INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (1, 99, 2, 0, 1, 0, 0, 1, 0, 0);
            INSERT OR REPLACE INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (1, 1, 1, 1, 1, 1, 20, 1, 0, 5);
            INSERT OR REPLACE INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (2, 1, 99, 1, 2, 1, 20, 1, 0, 6);
            INSERT OR REPLACE INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (3, 55, 1, 1, 1, 1, 20, 1, 0, 7);
            INSERT OR REPLACE INTO training_sessions (id, playerId, kind, startedAt, endedAt, score, dartsThrown, pointsScored, hits, attempts) VALUES (1, 99, 'BOBS_27', 1, 2, 0, 0, 0, 0, 0);
            """;

        var result = await Transfer.MergeAsync(new MemoryStream(Encoding.UTF8.GetBytes(export)));
        var again = await Transfer.MergeAsync(new MemoryStream(Encoding.UTF8.GetBytes(export)));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal((1, 1, 1, 0), (result.PlayersCreated, result.MatchesAdded, result.ThrowsAdded, result.TrainingSessionsAdded));
        var match = Assert.Single(await Repository.GetAllMatchesAsync());
        Assert.Null(match.WinnerPlayerId);
        Assert.Single(await Repository.GetMatchPlayersAsync(match.Id));
        Assert.Equal((0, 1), (again.MatchesAdded, again.MatchesSkipped));
    }

    // ---------------------------------------------------------------- ÉCHECS

    [Fact]
    public async Task Un_fichier_qui_n_est_pas_une_sauvegarde_est_refuse_sans_rien_changer()
    {
        await AddPlayer("Adrien");
        var before = TableCounts(Db);
        var changes = 0;
        Repository.Changed += (_, _) => changes++;

        var text = await Transfer.MergeAsync(new MemoryStream(Encoding.UTF8.GetBytes("Liste de courses :\n- du pain;\n")));
        var empty = await Transfer.MergeAsync(new MemoryStream());
        var missing = await Transfer.MergeAsync(Path.Combine(Path.GetTempPath(), "sambarrey_dart_absent_" + Guid.NewGuid().ToString("N")));

        Assert.False(text.IsSuccess);
        Assert.Equal("Fusion impossible : ce fichier ne contient aucune donnée Sambarrey Dart.", text.Message);
        Assert.False(empty.IsSuccess);
        Assert.False(missing.IsSuccess);
        Assert.StartsWith("Fusion impossible : ", missing.Message);
        Assert.Equal(before, TableCounts(Db));
        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task Une_sauvegarde_coupee_en_route_le_dit_en_clair_et_ne_change_rien()
    {
        await FillOther();
        using var whole = await ExportOf(_otherRepository);
        var text = Encoding.UTF8.GetString(whole.ToArray());
        var cut = Encoding.UTF8.GetBytes(text[..(text.IndexOf("INTO throws", StringComparison.Ordinal) + 60)]);
        await AddPlayer("Zoé");
        var before = TableCounts(Db);

        var merge = await Transfer.MergeAsync(new MemoryStream(cut));
        var import = await Transfer.ImportAsync(new MemoryStream(cut), replaceExisting: true);

        Assert.Equal("Fusion impossible : ce fichier est incomplet ou abîmé.", merge.Message);
        Assert.Equal("Import impossible : ce fichier est incomplet ou abîmé.", Assert.IsType<TransferResult.Failure>(import).Message);
        Assert.Equal(before, TableCounts(Db));
    }

    [Fact]
    public async Task Une_base_SQLite_qui_n_est_pas_celle_de_l_app_est_refusee()
    {
        using var folder = new TempFolder();
        var path = folder.File("autre.db");
        using (var foreign = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            foreign.Open();
            DartSchema.Execute(foreign, "CREATE TABLE notes (id INTEGER PRIMARY KEY, text TEXT)");
        }

        var result = await Transfer.MergeAsync(path);

        Assert.False(result.IsSuccess);
        Assert.Equal("Fusion impossible : ce fichier n'est pas une base Sambarrey Dart.", result.Message);
        Assert.Equal(0, result.MatchesAdded);
    }

    /// <summary>Tout passe ou rien ne passe : une source illisible en cours de route ne laisse pas
    /// une moitié de fusion derrière elle.</summary>
    [Fact]
    public async Task Une_fusion_qui_echoue_en_route_est_annulee_en_entier()
    {
        await AddPlayer("Zoé");
        var before = TableCounts(Db);
        var export =
            $"""
            INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (1, 'Adrien', '#FFFF6D00', 1, NULL);
            INSERT OR REPLACE INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'CRICKET', 0, 1, 'COMPLETED', 1, {Day}, NULL);
            INSERT OR REPLACE INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (2, 'MODE_INCONNU', 0, 1, 'COMPLETED', 1, {Day}, NULL);
            """;

        var result = await Transfer.MergeAsync(new MemoryStream(Encoding.UTF8.GetBytes(export)));

        Assert.False(result.IsSuccess);
        Assert.Contains("MODE_INCONNU", result.Message);
        Assert.Equal(before, TableCounts(Db));
        Assert.Equal(["Zoé"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
    }

    [Fact]
    public async Task Une_fusion_reussie_previent_les_abonnes_et_donne_son_bilan_en_une_phrase()
    {
        await FillOther();
        DataChangedEventArgs? change = null;
        Repository.Changed += (_, args) => change = args;

        var result = await MergeOther();

        Assert.NotNull(change);
        Assert.True(change.Touches(DartTables.Players) && change.Touches(DartTables.Throws) && change.Touches(DartTables.TrainingSessions));
        Assert.Equal(
            "Fusion terminée : 2 joueur(s) créé(s), 0 rapproché(s) ; 2 partie(s) ajoutée(s), 0 déjà présente(s) ; "
            + "4 lancer(s) ; 1 olympiade(s) ajoutée(s), 0 déjà présente(s) ; "
            + "2 séance(s) d'entraînement ajoutée(s), 0 déjà présente(s).",
            result.Message);
        Assert.Null(result.Error);
    }
}
