using System.Text;
using SambarreyDart.Data.Dao;
using SambarreyDart.Data.Schema;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// La sauvegarde SQL, aller et retour.
///
/// C'est le seul filet avant une installation risquée, et son défaut ne se voit pas : un export qui
/// oublie une table produit un fichier d'apparence normale, qu'on ne découvre incomplet qu'en le
/// restaurant, une fois l'original perdu. D'où un test qui remplit toutes les tables et vérifie
/// qu'elles reviennent toutes, pas seulement celles auxquelles on pensait le jour où on l'a écrit.
/// </summary>
public class DatabaseTransferTest : DatabaseTest
{
    /// <summary>Une date fixe : le test ne doit pas dépendre du jour où on le lance.</summary>
    private const long Day = 1_755_388_800_000L;

    private readonly DartDatabase _restored = DartDatabase.OpenInMemory();
    private readonly DartRepository _restoredRepository;

    public DatabaseTransferTest()
    {
        _restoredRepository = new DartRepository(_restored);
    }

    public override void Dispose()
    {
        _restored.Dispose();
        base.Dispose();
    }

    private static MemoryStream Text(string text) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task Un_export_restaure_toutes_les_tables_olympiades_comprises()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");

        var dartsMatchId = await CompletedMatch(
            gameType: GameType.X01_301,
            playerIds: [adrien, laura],
            winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 });
        await PlayTurn(dartsMatchId, adrien, turnIndex: 1, darts: [(20, 3), (19, 1), (5, 2)]);

        var olympiadId = await Repository.CreateOlympiadAsync("Olympiade du 15 août", eventDate: Day);
        var bleus = await Repository.AddOlympiadTeamAsync(olympiadId, "Les Bleus", "#FF2196F3", [adrien]);
        var rouges = await Repository.AddOlympiadTeamAsync(olympiadId, "Les Rouges", "#FFE53935", [laura]);
        await Repository.SetOlympiadScoreAsync(bleus, OlympiadSport.Petanque, 13.0);
        await Repository.SaveOlympiadMatchAsync(
            olympiadId: olympiadId,
            matchId: null,
            sport: OlympiadSport.PingPong,
            teamAId: bleus,
            teamBId: rouges,
            sets: [(21, 18), (15, 21), (21, 12)],
            teamAPlayerIds: [adrien],
            teamBPlayerIds: [laura]);
        await Repository.SetOlympiadDartsMatchAsync(olympiadId, dartsMatchId, selected: true);

        var sessionId = await Repository.StartTrainingSessionAsync(adrien, TrainingKind.SkillTest);
        await Repository.FinishTrainingSessionAsync(
            sessionId: sessionId, score: 450, dartsThrown: 30, pointsScored: 450, hits: 4, attempts: 20);

        using var file = new MemoryStream();
        var export = await new DatabaseTransfer(Repository).ExportAsync(file);
        Assert.IsType<TransferResult.Success>(export);
        // 2 joueurs, 1 partie, 2 participants, 3 lancers, 1 olympiade, 2 équipes, 2 membres, 1 score,
        // 1 partie retenue, 1 rencontre, 3 manches, 2 joueurs de rencontre, 1 séance.
        Assert.Equal("22 ligne(s) exportée(s).", export.Message);

        file.Position = 0;
        var import = await new DatabaseTransfer(_restoredRepository).ImportAsync(file, replaceExisting: true);
        Assert.IsType<TransferResult.Success>(import);

        // Les fléchettes d'abord : ce sont elles que l'export a toujours su faire.
        Assert.Equal(
            ["Adrien", "Laura"],
            (await _restoredRepository.GetAllPlayersAsync()).Select(player => player.Name).Order());
        Assert.Single(await _restoredRepository.GetAllMatchesAsync());
        Assert.Equal(3, (await _restoredRepository.GetMatchThrowsAsync(dartsMatchId)).Count);

        // Puis l'olympiade, que l'export laissait derrière lui.
        var olympiad = Assert.Single(await _restoredRepository.GetOlympiadsAsync());
        Assert.Equal("Olympiade du 15 août", olympiad.Name);
        Assert.Equal(Day, olympiad.EventDate);

        Assert.Equal(
            ["Les Bleus", "Les Rouges"],
            (await _restoredRepository.GetOlympiadTeamsAsync(olympiadId)).Select(team => team.Name));
        Assert.Equal(2, (await _restoredRepository.GetOlympiadMembersAsync(olympiadId)).Count);

        var score = Assert.Single(await _restoredRepository.GetOlympiadScoresAsync(olympiadId));
        Assert.Equal(OlympiadSport.Petanque, score.Sport);
        Assert.Equal(13.0, score.Value, 3);

        var match = Assert.Single(await _restoredRepository.GetOlympiadMatchesAsync(olympiadId));
        Assert.Equal(OlympiadSport.PingPong, match.Sport);
        Assert.Equal(
            [(21, 18), (15, 21), (21, 12)],
            (await _restoredRepository.GetOlympiadMatchSetsAsync(olympiadId))
                .OrderBy(set => set.SetIndex)
                .Select(set => (set.ScoreA, set.ScoreB)));
        Assert.Equal(2, (await _restoredRepository.GetOlympiadMatchPlayersAsync(olympiadId)).Count);
        Assert.Equal(
            [dartsMatchId],
            (await _restoredRepository.GetOlympiadDartsMatchesAsync(olympiadId)).Select(link => link.MatchId));

        // Et l'entraînement : une table de plus, donc un oubli d'export de plus possible.
        var session = Assert.Single(await _restoredRepository.GetTrainingSessionsAsync(adrien));
        Assert.Equal(TrainingKind.SkillTest, session.Kind);
        Assert.Equal(45.0, session.ThreeDartAverage, 3);
    }

    [Fact]
    public async Task Un_texte_sur_plusieurs_lignes_revient_intact()
    {
        const string announcement = "Au tour de l'as ;\n-- le vrai\n\nC'est à toi ;";
        await Repository.InsertPlayerAsync("Zoé", "#FFFF6D00", announcement);
        await Repository.InsertPlayerAsync("Barnabé", "#FFFF6D00");

        using var file = new MemoryStream();
        await new DatabaseTransfer(Repository).ExportAsync(file);
        file.Position = 0;
        var import = await new DatabaseTransfer(_restoredRepository).ImportAsync(file, replaceExisting: true);

        Assert.IsType<TransferResult.Success>(import);
        Assert.Equal(
            [("Barnabé", null), ("Zoé", announcement)],
            (await _restoredRepository.GetAllPlayersAsync()).Select(player => (player.Name, player.TurnAnnouncement)));
    }

    /// <summary>Chaque table de la base est exportée : en ajouter une sans l'exporter doit se voir.</summary>
    [Fact]
    public void Toutes_les_tables_de_la_base_sont_dans_la_liste_exportee()
    {
        var tables = new List<string>();
        using var command = Db.Connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'";
        using var reader = command.ExecuteReader();
        while (reader.Read()) tables.Add(reader.GetString(0));

        Assert.Equal(tables.Order(StringComparer.Ordinal), DartTables.All.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Un fichier qui n'est pas une sauvegarde ne doit rien effacer.
    ///
    /// L'import en mode « remplacer » vide les tables avant d'insérer : si le fichier choisi n'apporte
    /// rien, la base ne doit pas repartir vide pour autant. Le rollback est ce qui sépare « mauvais
    /// fichier » de « tout perdu ».
    /// </summary>
    [Fact]
    public async Task Un_import_qui_echoue_laisse_la_base_intacte()
    {
        await AddPlayer("Adrien");
        var changes = 0;
        Repository.Changed += (_, _) => changes++;

        var broken =
            $"""
            INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (7, 'Laura', '#FFFFFFFF', {Day});
            INSERT INTO players (id, name) VALUES (8);
            """;

        var result = await new DatabaseTransfer(Repository).ImportAsync(Text(broken), replaceExisting: true);

        Assert.IsType<TransferResult.Failure>(result);
        Assert.StartsWith("Import impossible : ", result.Message);
        Assert.Equal(["Adrien"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
        Assert.Equal(0, changes);
    }

    /// <summary>Les instructions hors sauvegarde sont ignorées, pas rejouées.</summary>
    [Fact]
    public async Task Seuls_les_insert_et_delete_sur_les_tables_connues_sont_rejoues()
    {
        var statements =
            $"""
            DROP TABLE players;
            INSERT INTO secrets (id) VALUES (1);
            DELETE FROM players_backup;
            INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (1, 'Adrien', '#FFFF6D00', {Day});
            """;

        var result = await new DatabaseTransfer(Repository).ImportAsync(Text(statements), replaceExisting: false);

        Assert.Equal(new TransferResult.Success("1 instruction(s) appliquée(s) (3 instruction(s) ignorée(s))."), result);
        Assert.Equal(["Adrien"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
    }

    // ------------------------------------------------ HORS ANCIENNE SUITE

    /// <summary>Restaurer un fichier étranger ne doit pas vider la base pour ne rien y remettre.</summary>
    [Fact]
    public async Task Remplacer_par_un_fichier_sans_donnees_est_refuse()
    {
        await AddPlayer("Camille");

        var result = await new DatabaseTransfer(Repository).ImportAsync(Text("DROP TABLE players;"), replaceExisting: true);

        Assert.IsType<TransferResult.Failure>(result);
        Assert.Single(await Repository.GetAllPlayersAsync());
    }

    [Fact]
    public async Task Remplacer_par_un_fichier_sans_joueur_est_refuse()
    {
        await AddPlayer("Zoé");
        var file = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'CRICKET', 0, 1, 'COMPLETED', NULL, 1, NULL);"));

        var result = await new DatabaseTransfer(Repository).ImportAsync(file, replaceExisting: true);

        Assert.Equal("Import impossible : ce fichier ne contient aucun joueur.", Assert.IsType<TransferResult.Failure>(result).Message);
        Assert.Equal(["Zoé"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
        Assert.Empty(await Repository.GetAllMatchesAsync());
    }

    [Fact]
    public async Task L_avancement_d_une_fusion_progresse_jusqu_au_bout()
    {
        var file = new System.Text.StringBuilder()
            .AppendLine($"INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (1, 'Camille', '#FFFFFFFF', {Day});")
            .AppendLine("INSERT INTO matches (id, gameType, startingScore, doubleOut, status, createdAt) "
                + $"VALUES (1, 'X01_501', 501, 0, 'COMPLETED', {Day});");
        for (var id = 1; id <= 2000; id++)
        {
            file.AppendLine("INSERT INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) "
                + $"VALUES ({id}, 1, 1, 1, 1, 1, 20, 1, 0, {Day});");
        }

        var progress = new ProgressLog();
        var result = await new DatabaseTransfer(Repository).MergeAsync(Text(file.ToString()), progress);

        Assert.Equal(2000, result.ThrowsAdded);
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.InRange(progress.Values[^1], 0.8, 1.0);
        Assert.True(progress.Values.Count > 10);
    }

    private sealed class ProgressLog : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    /// <summary>
    /// Une ligne autorisée ne doit pas servir de cheval de Troie : ce qui suit son premier
    /// point-virgule n'est pas exécuté.
    /// </summary>
    [Fact]
    public async Task Une_instruction_cachee_derriere_une_instruction_autorisee_n_est_pas_executee()
    {
        await AddPlayer("Adrien");
        var statements =
            $"INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (7, 'Laura', '#FFFFFFFF', {Day}); DROP TABLE throws; DELETE FROM players";

        var result = await new DatabaseTransfer(Repository).ImportAsync(Text(statements), replaceExisting: false);

        Assert.IsType<TransferResult.Success>(result);
        Assert.True(DartSchema.HasTable(Db.Connection, "throws"));
        Assert.Equal(["Adrien", "Laura"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
    }

    [Fact]
    public async Task Sans_remplacement_les_lignes_presentes_qui_ne_sont_pas_dans_le_fichier_restent()
    {
        var adrien = await AddPlayer("Adrien");
        var statements = $"INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES ({adrien + 1}, 'Laura', '#FFFFFFFF', {Day}, NULL);";

        await new DatabaseTransfer(Repository).ImportAsync(Text(statements), replaceExisting: false);
        Assert.Equal(["Adrien", "Laura"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));

        await new DatabaseTransfer(Repository).ImportAsync(Text(statements), replaceExisting: true);
        Assert.Equal(["Laura"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
    }

    [Fact]
    public async Task L_import_previent_les_abonnes_que_tout_a_change()
    {
        DataChangedEventArgs? change = null;
        Repository.Changed += (_, args) => change = args;

        await new DatabaseTransfer(Repository).ImportAsync(
            Text($"INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (1, 'Adrien', '#FFFF6D00', {Day});"),
            replaceExisting: false);

        Assert.NotNull(change);
        Assert.Equal(DartTables.All.Order(), change.Tables.Order());
    }

    /// <summary>
    /// Le fichier tel que l'ancienne app Android l'écrit : en-tête de commentaires, une section par
    /// table, <c>INSERT OR REPLACE</c>, réels à la mode de Kotlin, apostrophes doublées.
    /// </summary>
    [Fact]
    public async Task Une_sauvegarde_de_l_ancienne_app_Android_s_importe()
    {
        const string android =
            """
            -- Sambarrey Dart - sauvegarde SQL
            -- Générée le 14/12/2026 21:30
            -- Restauration : Paramètres > Base de données > Importer

            -- Table : players
            INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (3, 'Adrien', '#FFFF6D00', 1755388800000, 'Au tour de l''as');
            INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (5, 'Laura', '#FF2196F3', 1755388800001, NULL);

            -- Table : matches
            INSERT OR REPLACE INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (12, 'X01_TEAM', 501, 1, 'COMPLETED', 3, 1755388900000, 1755389900000);

            -- Table : match_players
            INSERT OR REPLACE INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (12, 3, 1, 0, 1, 0, 1, 1, 0, 0);
            INSERT OR REPLACE INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (12, 5, 2, 0, 0, 0, 2, 2, 0, 0);

            -- Table : throws
            INSERT OR REPLACE INTO throws (id, matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (40, 12, 3, 1, 1, 1, 20, 3, 0, 1755388910000);

            -- Table : olympiads
            INSERT OR REPLACE INTO olympiads (id, name, createdAt, eventDate) VALUES (2, 'Olympiade d''été', 1755388800000, 1755302400000);

            -- Table : olympiad_teams
            INSERT OR REPLACE INTO olympiad_teams (id, olympiadId, name, colorHex, orderPosition) VALUES (8, 2, 'Les Bleus', '#FF2196F3', 1);

            -- Table : olympiad_team_members

            -- Table : olympiad_scores
            INSERT OR REPLACE INTO olympiad_scores (teamId, sport, value) VALUES (8, 'PETANQUE', 13.0);
            INSERT OR REPLACE INTO olympiad_scores (teamId, sport, value) VALUES (8, 'DARTS', 1.25E1);

            -- Table : olympiad_darts_matches

            -- Table : olympiad_matches

            -- Table : olympiad_match_sets

            -- Table : olympiad_match_players

            -- Table : training_sessions
            INSERT OR REPLACE INTO training_sessions (id, playerId, kind, startedAt, endedAt, score, dartsThrown, pointsScored, hits, attempts) VALUES (6, 3, 'BOBS_27', 1755390000000, NULL, 0, 0, 0, 0, 0);

            """;

        var result = await new DatabaseTransfer(Repository).ImportAsync(Text(android.ReplaceLineEndings("\r\n")), replaceExisting: true);

        Assert.Equal(new TransferResult.Success("11 instruction(s) appliquée(s)."), result);
        var adrien = await Repository.GetPlayerByIdAsync(3);
        Assert.Equal("Au tour de l'as", adrien?.TurnAnnouncement);
        var match = await Repository.GetMatchByIdAsync(12);
        Assert.Equal(GameType.X01Team, match?.GameType);
        Assert.Equal(3, match?.WinnerPlayerId);
        Assert.Equal([1, 2], (await Repository.GetMatchPlayersAsync(12)).Select(player => player.TeamNumber));
        Assert.Equal("Olympiade d'été", (await Repository.GetOlympiadAsync(2))?.Name);
        Assert.Equal(
            [12.5, 13.0],
            (await Repository.GetOlympiadScoresAsync(2)).Select(score => score.Value).Order());
        Assert.Equal(1, Count(Db, DartTables.TrainingSessions));
    }

    /// <summary>Le fichier écrit ici a exactement la forme de celui de l'ancienne app.</summary>
    [Fact]
    public async Task L_export_a_le_format_de_l_ancienne_app()
    {
        new PlayerDao(Db).InsertPlayer(
            new PlayerEntity { Name = "L'as", AvatarColorHex = "#FFFF6D00", CreatedAt = Day, TurnAnnouncement = null });
        var olympiadId = new OlympiadDao(Db).InsertOlympiad(new OlympiadEntity { Name = "Été", CreatedAt = Day, EventDate = Day });
        var teamId = new OlympiadDao(Db).InsertTeam(
            new OlympiadTeamEntity { OlympiadId = olympiadId, Name = "Bleus", ColorHex = "#FF2196F3", OrderPosition = 1 });
        new OlympiadDao(Db).UpsertScore(new OlympiadScoreEntity { TeamId = teamId, Sport = OlympiadSport.Petanque, Value = 13.0 });
        new OlympiadDao(Db).UpsertScore(new OlympiadScoreEntity { TeamId = teamId, Sport = OlympiadSport.Volley, Value = 2.5 });

        using var file = new MemoryStream();
        await new DatabaseTransfer(Repository).ExportAsync(file);
        var bytes = file.ToArray();
        var lines = Encoding.UTF8.GetString(bytes).Split('\n');

        // Ni marque d'ordre des octets, ni retour chariot : le fichier est le même d'où qu'il vienne.
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Equal("-- Sambarrey Dart - sauvegarde SQL", lines[0]);
        Assert.Matches(@"^-- Générée le \d{2}/\d{2}/\d{4} \d{2}:\d{2}$", lines[1]);
        Assert.Equal("-- Restauration : Paramètres > Base de données > Importer", lines[2]);
        Assert.Equal("", lines[3]);
        Assert.Equal("-- Table : players", lines[4]);
        Assert.Equal(
            $"INSERT OR REPLACE INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (1, 'L''as', '#FFFF6D00', {Day}, NULL);",
            lines[5]);
        Assert.Equal("", lines[6]);
        Assert.Equal("-- Table : matches", lines[7]);
        Assert.Contains("INSERT OR REPLACE INTO olympiad_scores (teamId, sport, value) VALUES (1, 'PETANQUE', 13.0);", lines);
        Assert.Contains("INSERT OR REPLACE INTO olympiad_scores (teamId, sport, value) VALUES (1, 'VOLLEY', 2.5);", lines);
        Assert.Equal(
            DartTables.All.Select(table => $"-- Table : {table}"),
            lines.Where(line => line.StartsWith("-- Table : ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Le_nom_de_fichier_propose_porte_la_date_et_l_heure()
    {
        Assert.Matches(@"^sambarrey_dart_\d{8}_\d{4}\.sql$", DatabaseTransfer.SuggestedFileName());
    }

    // ------------------------------------------------ LECTURE DU FICHIER

    [Theory]
    [InlineData("INSERT INTO players (id) VALUES (1)", "players")]
    [InlineData("insert or replace into `match_players`(matchId) values (1)", "match_players")]
    [InlineData("INSERT INTO \"throws\" VALUES (1)", "throws")]
    [InlineData("DELETE FROM [olympiads]", "olympiads")]
    [InlineData("delete from training_sessions where id = 1", "training_sessions")]
    [InlineData("INSERT INTO players_backup (id) VALUES (1)", "players_backup")]
    [InlineData("DROP TABLE players", null)]
    [InlineData("UPDATE players SET name = 'x'", null)]
    [InlineData("REPLACE INTO players (id) VALUES (1)", null)]
    [InlineData("ATTACH DATABASE 'x' AS y", null)]
    [InlineData("INSERT players", null)]
    [InlineData("DELETE players", null)]
    [InlineData("", null)]
    public void La_table_visee_est_lue_exactement(string statement, string? expected)
    {
        // « INSERT players » : sans INTO, le mot lu est INSERT lui-même, qui n'est pas une table.
        var table = SqlScript.TargetTable(statement);
        if (expected is null)
        {
            Assert.False(SqlScript.IsAllowedStatement(statement));
        }
        else
        {
            Assert.Equal(expected, table);
        }
    }

    [Fact]
    public void Les_tables_inconnues_et_les_noms_qui_contiennent_un_nom_connu_sont_refuses()
    {
        Assert.True(SqlScript.IsAllowedStatement("INSERT INTO PLAYERS (id) VALUES (1)"));
        Assert.True(SqlScript.IsAllowedStatement("DELETE FROM olympiad_match_players"));
        Assert.False(SqlScript.IsAllowedStatement("INSERT INTO players_backup (id) VALUES (1)"));
        Assert.False(SqlScript.IsAllowedStatement("INSERT INTO sqlite_master (name) VALUES ('x')"));
        Assert.False(SqlScript.IsAllowedStatement("DELETE FROM room_master_table"));
    }

    [Fact]
    public void Le_fichier_est_decoupe_en_instructions_sans_commentaires_ni_lignes_vides()
    {
        const string file =
            """
            -- un commentaire

            INSERT INTO players (id, name)
              VALUES (1, 'Adrien');
               DELETE FROM throws;
            INSERT INTO matches (id) VALUES (2)
            """;

        var statements = SqlScript.ReadStatements(new StringReader(file));

        Assert.Equal(
            ["INSERT INTO players (id, name) VALUES (1, 'Adrien')", "DELETE FROM throws", "INSERT INTO matches (id) VALUES (2)"],
            statements);
    }
}
