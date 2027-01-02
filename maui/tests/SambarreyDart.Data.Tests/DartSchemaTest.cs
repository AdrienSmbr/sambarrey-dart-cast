using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Data.Schema;
using SambarreyDart.Data.Tests.Support;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// Le schéma, contre celui que l'ancienne app (Room, version 9) attendait vraiment.
///
/// Les <c>CREATE TABLE</c> sont écrits à la main. Un type, une contrainte ou un index qui s'écarte de
/// l'ancien schéma, et la base de l'ancienne tablette ne se lit plus comme prévu, ou son export ne
/// s'importe plus. Le schéma attendu est donc recopié ici une seconde fois, à partir des entités de
/// l'ancienne app, table par table, colonne par colonne, index par index : les deux écritures doivent
/// tomber d'accord.
/// </summary>
public class DartSchemaTest
{
    /// <summary>Le schéma Room version 9, d'après les entités de l'ancienne app.</summary>
    private static readonly SortedDictionary<string, string> Expected = new(StringComparer.Ordinal)
    {
        ["players"] = Describe(
            ["id INTEGER 1 1", "name TEXT 1 0", "avatarColorHex TEXT 1 0", "createdAt INTEGER 1 0", "turnAnnouncement TEXT 0 0"],
            [],
            []),
        ["matches"] = Describe(
            [
                "id INTEGER 1 1", "gameType TEXT 1 0", "startingScore INTEGER 1 0", "doubleOut INTEGER 1 0",
                "status TEXT 1 0", "winnerPlayerId INTEGER 0 0", "createdAt INTEGER 1 0", "endedAt INTEGER 0 0",
            ],
            [],
            []),
        ["match_players"] = Describe(
            [
                "matchId INTEGER 1 1", "playerId INTEGER 1 2", "orderPosition INTEGER 1 0", "finalScore INTEGER 1 0",
                "isWinner INTEGER 1 0", "killerTargetNumber INTEGER 1 0", "teamNumber INTEGER 1 0",
                "finalRank INTEGER 1 0", "killerEliminations INTEGER 1 0", "wasEliminated INTEGER 1 0",
            ],
            ["matches matchId id", "players playerId id"],
            ["matchId", "playerId"]),
        ["throws"] = Describe(
            [
                "id INTEGER 1 1", "matchId INTEGER 1 0", "playerId INTEGER 1 0", "legIndex INTEGER 1 0",
                "turnIndex INTEGER 1 0", "dartIndex INTEGER 1 0", "baseValue INTEGER 1 0", "multiplier INTEGER 1 0",
                "isBust INTEGER 1 0", "timestamp INTEGER 1 0",
            ],
            ["matches matchId id", "players playerId id"],
            ["matchId", "playerId"]),
        ["olympiads"] = Describe(
            ["id INTEGER 1 1", "name TEXT 1 0", "createdAt INTEGER 1 0", "eventDate INTEGER 1 0"],
            [],
            []),
        ["olympiad_teams"] = Describe(
            ["id INTEGER 1 1", "olympiadId INTEGER 1 0", "name TEXT 1 0", "colorHex TEXT 1 0", "orderPosition INTEGER 1 0"],
            ["olympiads olympiadId id"],
            ["olympiadId"]),
        ["olympiad_team_members"] = Describe(
            ["teamId INTEGER 1 1", "playerId INTEGER 1 2"],
            ["olympiad_teams teamId id", "players playerId id"],
            ["teamId", "playerId"]),
        ["olympiad_scores"] = Describe(
            ["teamId INTEGER 1 1", "sport TEXT 1 2", "value REAL 1 0"],
            ["olympiad_teams teamId id"],
            ["teamId"]),
        ["olympiad_darts_matches"] = Describe(
            ["olympiadId INTEGER 1 1", "matchId INTEGER 1 2"],
            ["olympiads olympiadId id", "matches matchId id"],
            ["olympiadId", "matchId"]),
        ["olympiad_matches"] = Describe(
            [
                "id INTEGER 1 1", "olympiadId INTEGER 1 0", "sport TEXT 1 0", "teamAId INTEGER 1 0",
                "teamBId INTEGER 1 0", "playedAt INTEGER 1 0",
            ],
            ["olympiads olympiadId id", "olympiad_teams teamAId id", "olympiad_teams teamBId id"],
            ["olympiadId", "teamAId", "teamBId"]),
        ["olympiad_match_sets"] = Describe(
            ["matchId INTEGER 1 1", "setIndex INTEGER 1 2", "scoreA INTEGER 1 0", "scoreB INTEGER 1 0"],
            ["olympiad_matches matchId id"],
            ["matchId"]),
        ["olympiad_match_players"] = Describe(
            ["matchId INTEGER 1 1", "playerId INTEGER 1 2", "isTeamA INTEGER 1 0"],
            ["olympiad_matches matchId id", "players playerId id"],
            ["matchId", "playerId"]),
        ["training_sessions"] = Describe(
            [
                "id INTEGER 1 1", "playerId INTEGER 1 0", "kind TEXT 1 0", "startedAt INTEGER 1 0", "endedAt INTEGER 0 0",
                "score INTEGER 1 0", "dartsThrown INTEGER 1 0", "pointsScored INTEGER 1 0", "hits INTEGER 1 0",
                "attempts INTEGER 1 0",
            ],
            ["players playerId id"],
            ["playerId"]),
    };

    /// <summary>
    /// Écrit le schéma attendu d'une table sous la forme que rend <see cref="SchemaSnapshot.Table"/>.
    /// Toutes les clés étrangères sont en <c>ON UPDATE NO ACTION ON DELETE CASCADE</c>, et tous les
    /// index s'appellent <c>index_&lt;table&gt;_&lt;colonne&gt;</c> : le nom de la table est ajouté après.
    /// </summary>
    private static string Describe(string[] columns, string[] foreignKeys, string[] indexedColumns) =>
        string.Join(
            "|",
            string.Join(";", columns.Order(StringComparer.Ordinal)),
            string.Join(";", foreignKeys.Select(key => $"{key} NO ACTION CASCADE").Order(StringComparer.Ordinal)),
            string.Join(";", indexedColumns));

    /// <summary>Met <see cref="Expected"/> sous la forme de <see cref="SchemaSnapshot.Of"/>.</summary>
    private static SortedDictionary<string, string> ExpectedSnapshot()
    {
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (table, description) in Expected)
        {
            var parts = description.Split('|');
            var columns = parts[0].Split(';');
            var foreignKeys = parts[1].Length == 0 ? [] : parts[1].Split(';');
            var indices = parts[2].Length == 0
                ? []
                : parts[2].Split(';').Select(column => $"index_{table}_{column}({column}) unique=0").Order(StringComparer.Ordinal).ToArray();
            snapshot[table] =
                $"colonnes=[{string.Join(", ", columns)}] clésÉtrangères=[{string.Join(", ", foreignKeys)}] index=[{string.Join(", ", indices)}]";
        }
        return snapshot;
    }

    private static SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        return connection;
    }

    private static void SetUserVersion(SqliteConnection connection, int version) =>
        DartSchema.Execute(connection, $"PRAGMA user_version = {version}");

    // ------------------------------------------------------ CRÉATION À NEUF

    [Fact]
    public void Le_schema_cree_a_neuf_est_exactement_celui_de_Room_version_9()
    {
        using var db = DartDatabase.OpenInMemory();

        var actual = SchemaSnapshot.Of(db.Connection);

        // Sans ce garde-fou, deux schémas vides passeraient le test.
        Assert.Equal(13, Expected.Count);
        Assert.Equal(DartTables.All.Order(StringComparer.Ordinal), actual.Keys);
        var expected = ExpectedSnapshot();
        foreach (var table in DartTables.All) Assert.Equal(expected[table], actual[table]);
    }

    [Fact]
    public void Les_colonnes_d_une_base_neuve_sont_dans_l_ordre_des_entites()
    {
        using var db = DartDatabase.OpenInMemory();

        Assert.Equal(
            ["matchId", "playerId", "orderPosition", "finalScore", "isWinner", "killerTargetNumber", "teamNumber", "finalRank", "killerEliminations", "wasEliminated"],
            ColumnNames(db.Connection, "match_players"));
        Assert.Equal(["id", "name", "avatarColorHex", "createdAt", "turnAnnouncement"], ColumnNames(db.Connection, "players"));
        Assert.Equal(["id", "name", "createdAt", "eventDate"], ColumnNames(db.Connection, "olympiads"));
    }

    [Fact]
    public void Une_base_neuve_porte_la_version_9_et_les_cles_etrangeres_actives()
    {
        using var db = DartDatabase.OpenInMemory();

        Assert.Equal(9, DartDatabase.SchemaVersion);
        Assert.Equal(9, DartSchema.ReadUserVersion(db.Connection));
        using var command = db.Connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void Les_identifiants_ne_sont_jamais_reattribues_apres_suppression()
    {
        // AUTOINCREMENT, comme dans Room : un joueur supprimé ne cède pas son numéro au suivant.
        using var db = DartDatabase.OpenInMemory();
        var dao = new PlayerDao(db);
        var first = dao.InsertPlayer(new PlayerEntity { Name = "Adrien" });
        dao.DeletePlayer(new PlayerEntity { Id = first });

        var second = dao.InsertPlayer(new PlayerEntity { Name = "Laura" });

        Assert.True(second > first);
    }

    // ------------------------------------------------------------ MIGRATIONS

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Une_base_d_une_version_anterieure_arrive_au_meme_schema(int version)
    {
        using var connection = OpenRaw();
        DartSchema.CreateLegacy(connection, version);
        SetUserVersion(connection, version);

        DartSchema.EnsureLatest(connection);

        Assert.Equal(ExpectedSnapshot(), SchemaSnapshot.Of(connection));
        Assert.Equal(9, DartSchema.ReadUserVersion(connection));
    }

    /// <summary>
    /// Depuis la v6 sur une base nue : c'est le chemin d'une tablette qui n'a jamais vu l'olympiade.
    /// Les migrations doivent se suffire à elles-mêmes.
    /// </summary>
    [Fact]
    public void Le_schema_d_olympiade_migre_est_exactement_celui_attendu()
    {
        using var connection = OpenRaw();

        DartMigrations.Apply(connection, 6, 9);

        var expected = ExpectedSnapshot();
        var migrated = SchemaSnapshot.Of(connection, "olympiad%");
        Assert.Equal(8, migrated.Count);
        foreach (var (table, schema) in migrated) Assert.Equal(expected[table], schema);
    }

    /// <summary>
    /// Le chemin qui a planté une fois : une base déjà en v7. Elle doit repartir d'une v7 telle
    /// qu'elle a été installée et arriver au même schéma qu'une base neuve.
    /// </summary>
    [Fact]
    public void Une_base_deja_en_v7_arrive_au_meme_schema()
    {
        using var connection = OpenRaw();
        DartMigrations.Apply(connection, 6, 7);
        DartSchema.Execute(connection, "INSERT INTO olympiads (name, createdAt) VALUES ('Ancienne', 1750000000000)");

        DartMigrations.Apply(connection, 7, 8);

        var expected = ExpectedSnapshot();
        foreach (var (table, schema) in SchemaSnapshot.Of(connection, "olympiad%")) Assert.Equal(expected[table], schema);

        // Une olympiade enregistrée avant la colonne reprend sa date de création : un zéro l'aurait
        // datée de 1970 dans la liste.
        Assert.Equal(1_750_000_000_000L, ScalarLong(connection, "SELECT eventDate FROM olympiads"));
    }

    /// <summary>
    /// Le chemin qui a planté sur la tablette : une v7 qui a déjà <c>eventDate</c> (brouillon de la
    /// migration 6 vers 7). Rejouer l'<c>ALTER TABLE</c> plantait sur « duplicate column name ».
    /// </summary>
    [Fact]
    public void Une_v7_qui_porte_deja_eventDate_arrive_quand_meme_en_v8()
    {
        using var connection = OpenRaw();
        DartMigrations.Apply(connection, 6, 7);
        // Ce que le brouillon disparu faisait déjà à ce stade.
        DartSchema.Execute(connection, "ALTER TABLE olympiads ADD COLUMN eventDate INTEGER NOT NULL DEFAULT 0");
        DartSchema.Execute(
            connection,
            "INSERT INTO olympiads (name, createdAt, eventDate) VALUES ('Ancienne', 1750000000000, 1750000000000)");

        DartMigrations.Apply(connection, 7, 8);

        var expected = ExpectedSnapshot();
        foreach (var (table, schema) in SchemaSnapshot.Of(connection, "olympiad%")) Assert.Equal(expected[table], schema);
        Assert.Equal(1_750_000_000_000L, ScalarLong(connection, "SELECT eventDate FROM olympiads"));
    }

    /// <summary>v9 : la table d'entraînement, sur une base déjà pleine.</summary>
    [Fact]
    public void La_table_d_entrainement_est_celle_attendue_et_les_donnees_existantes_survivent()
    {
        using var connection = OpenRaw();
        DartMigrations.Apply(connection, 6, 8);
        DartSchema.Execute(
            connection, "INSERT INTO olympiads (name, createdAt, eventDate) VALUES ('Ancienne', 1750000000000, 1750000000000)");

        DartMigrations.Apply(connection, 8, 9);

        Assert.Equal(ExpectedSnapshot()["training_sessions"], SchemaSnapshot.Table(connection, "training_sessions"));
        // La table d'olympiade créée deux versions plus tôt n'a pas bougé.
        Assert.Equal(1L, ScalarLong(connection, "SELECT COUNT(*) FROM olympiads"));
    }

    [Fact]
    public void La_migration_vers_la_v6_rend_leur_premiere_place_aux_anciens_vainqueurs()
    {
        using var connection = OpenRaw();
        DartSchema.CreateLegacy(connection, 5);
        SetUserVersion(connection, 5);
        DartSchema.Execute(connection, "INSERT INTO players (id, name, avatarColorHex, createdAt) VALUES (1, 'Adrien', '#FFFF6D00', 1), (2, 'Laura', '#FF2196F3', 2)");
        DartSchema.Execute(connection, "INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'X01_501', 501, 1, 'COMPLETED', 1, 10, 20), (2, 'CRICKET', 0, 1, 'IN_PROGRESS', NULL, 30, NULL)");
        DartSchema.Execute(connection, "INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner) VALUES (1, 1, 1, 0, 1), (1, 2, 2, 0, 0), (2, 1, 1, 0, 1)");

        DartSchema.EnsureLatest(connection);

        // Le vainqueur d'une partie terminée retrouve sa place ; le perdant et la partie en cours
        // restent à 0, on ne sait pas les reconstituer.
        Assert.Equal(1L, ScalarLong(connection, "SELECT finalRank FROM match_players WHERE matchId = 1 AND playerId = 1"));
        Assert.Equal(0L, ScalarLong(connection, "SELECT finalRank FROM match_players WHERE matchId = 1 AND playerId = 2"));
        Assert.Equal(0L, ScalarLong(connection, "SELECT finalRank FROM match_players WHERE matchId = 2 AND playerId = 1"));
    }

    [Fact]
    public void Rejouer_les_migrations_sur_une_base_a_jour_ne_change_rien()
    {
        using var connection = OpenRaw();
        DartSchema.CreateLegacy(connection, 9);

        DartMigrations.Apply(connection, 1, 9);

        Assert.Equal(ExpectedSnapshot(), SchemaSnapshot.Of(connection));
    }

    // -------------------------------------------------- OUVERTURE DE FICHIERS

    [Fact]
    public void Un_fichier_neuf_est_cree_puis_rouvert_avec_ses_donnees()
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);

        using (var db = DartDatabase.Open(path))
        {
            new PlayerDao(db).InsertPlayer(new PlayerEntity { Name = "Adrien" });
        }

        using (var reopened = DartDatabase.Open(path))
        {
            Assert.Equal(["Adrien"], new PlayerDao(reopened).GetAllPlayers().Select(player => player.Name));
            Assert.Equal(ExpectedSnapshot(), SchemaSnapshot.Of(reopened.Connection));
        }
    }

    /// <summary>
    /// La base de l'ancienne tablette, telle que Room la laisse : version 9, colonnes ajoutées par
    /// migration (donc avec leur valeur par défaut), et les deux tables de service de Room et d'Android.
    /// </summary>
    [Fact]
    public void Une_base_Room_version_9_s_ouvre_telle_quelle()
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        using (var room = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            room.Open();
            DartSchema.CreateLegacy(room, 9);
            DartSchema.Execute(room, "CREATE TABLE room_master_table (id INTEGER PRIMARY KEY,identity_hash TEXT)");
            DartSchema.Execute(room, "CREATE TABLE android_metadata (locale TEXT)");
            DartSchema.Execute(room, "INSERT INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (4, 'Adrien', '#FFFF6D00', 1, 'Au tour du champion')");
            DartSchema.Execute(room, "INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (9, 'KILLER_COMPETITIVE_TEAM', 0, 1, 'COMPLETED', 4, 10, 20)");
            DartSchema.Execute(room, "INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated) VALUES (9, 4, 1, 0, 1, 17, 2, 1, 3, 0)");
            SetUserVersion(room, 9);
        }

        using var db = DartDatabase.Open(path);

        var player = Assert.Single(new PlayerDao(db).GetAllPlayers());
        Assert.Equal(new PlayerEntity { Id = 4, Name = "Adrien", AvatarColorHex = "#FFFF6D00", CreatedAt = 1, TurnAnnouncement = "Au tour du champion" }, player);
        var match = new MatchDao(db).GetMatchById(9);
        Assert.Equal(GameType.KillerCompetitiveTeam, match?.GameType);
        Assert.Equal(MatchStatus.Completed, match?.Status);
        var matchPlayer = Assert.Single(new MatchDao(db).GetMatchPlayers(9));
        Assert.Equal(
            new MatchPlayerEntity
            {
                MatchId = 9, PlayerId = 4, OrderPosition = 1, IsWinner = true, KillerTargetNumber = 17, TeamNumber = 2,
                FinalRank = 1, KillerEliminations = 3,
            },
            matchPlayer);
        // Les tables de service de Room sont laissées où elles sont.
        Assert.True(DartSchema.HasTable(db.Connection, "room_master_table"));
    }

    [Fact]
    public void Un_fichier_Room_plus_ancien_est_migre_a_l_ouverture_sans_rien_perdre()
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        using (var room = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            room.Open();
            DartSchema.CreateLegacy(room, 3);
            DartSchema.Execute(room, "INSERT INTO players (id, name, avatarColorHex, createdAt, turnAnnouncement) VALUES (1, 'Adrien', '#FFFF6D00', 1, NULL)");
            DartSchema.Execute(room, "INSERT INTO matches (id, gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt) VALUES (1, 'KILLER', 0, 1, 'COMPLETED', 1, 10, 20)");
            DartSchema.Execute(room, "INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner, killerTargetNumber) VALUES (1, 1, 1, 0, 1, 12)");
            DartSchema.Execute(room, "INSERT INTO throws (matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp) VALUES (1, 1, 1, 1, 1, 12, 2, 0, 15)");
            SetUserVersion(room, 3);
        }

        using var db = DartDatabase.Open(path);

        Assert.Equal(9, DartSchema.ReadUserVersion(db.Connection));
        Assert.Equal(ExpectedSnapshot(), SchemaSnapshot.Of(db.Connection));
        var matchPlayer = Assert.Single(new MatchDao(db).GetMatchPlayers(1));
        Assert.Equal(12, matchPlayer.KillerTargetNumber);
        Assert.Equal(1, matchPlayer.FinalRank);
        Assert.Single(new MatchDao(db).GetMatchThrows(1));
    }

    [Fact]
    public void Une_base_d_une_version_plus_recente_est_refusee_sans_etre_touchee()
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        using (var future = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            future.Open();
            DartSchema.CreateLatest(future);
            SetUserVersion(future, 10);
        }

        var error = Assert.Throws<InvalidOperationException>(() => DartDatabase.Open(path));

        Assert.Contains("version 10", error.Message);
    }

    private static List<string> ColumnNames(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(`{table}`)";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read()) names.Add(reader.GetString(1));
        return names;
    }

    private static long ScalarLong(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }
}
