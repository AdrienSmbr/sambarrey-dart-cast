using Microsoft.Data.Sqlite;

namespace SambarreyDart.Data.Schema;

/// <summary>
/// Le schéma Room version 9 de l'ancienne app, écrit à la main, et les migrations qui y mènent.
///
/// Les instructions de création reprennent le format exact que Room génère (noms entre accents graves,
/// contraintes, index <c>index_&lt;table&gt;_&lt;colonne&gt;</c>) : une base créée ici et une base créée
/// par l'ancienne app ont le même schéma, donc un export de l'une s'importe dans l'autre.
/// </summary>
internal static class DartSchema
{
    public const int Version = 9;

    /// <summary>Les tables de données, parents avant enfants (ordre sûr pour insérer).</summary>
    public static readonly IReadOnlyList<string> Tables =
    [
        "players",
        "matches",
        "match_players",
        "throws",
        "olympiads",
        "olympiad_teams",
        "olympiad_team_members",
        "olympiad_scores",
        "olympiad_darts_matches",
        "olympiad_matches",
        "olympiad_match_sets",
        "olympiad_match_players",
        "training_sessions",
    ];

    /// <summary>Création à neuf, directement en version 9.</summary>
    private static readonly string[] CreateStatements =
    [
        "CREATE TABLE IF NOT EXISTS `players` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `name` TEXT NOT NULL, `avatarColorHex` TEXT NOT NULL, `createdAt` INTEGER NOT NULL, `turnAnnouncement` TEXT)",

        "CREATE TABLE IF NOT EXISTS `matches` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `gameType` TEXT NOT NULL, `startingScore` INTEGER NOT NULL, `doubleOut` INTEGER NOT NULL, `status` TEXT NOT NULL, `winnerPlayerId` INTEGER, `createdAt` INTEGER NOT NULL, `endedAt` INTEGER)",

        "CREATE TABLE IF NOT EXISTS `match_players` (`matchId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, `orderPosition` INTEGER NOT NULL, `finalScore` INTEGER NOT NULL, `isWinner` INTEGER NOT NULL, `killerTargetNumber` INTEGER NOT NULL, `teamNumber` INTEGER NOT NULL, `finalRank` INTEGER NOT NULL, `killerEliminations` INTEGER NOT NULL, `wasEliminated` INTEGER NOT NULL, PRIMARY KEY(`matchId`, `playerId`), FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_match_players_matchId` ON `match_players` (`matchId`)",
        "CREATE INDEX IF NOT EXISTS `index_match_players_playerId` ON `match_players` (`playerId`)",

        "CREATE TABLE IF NOT EXISTS `throws` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `matchId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, `legIndex` INTEGER NOT NULL, `turnIndex` INTEGER NOT NULL, `dartIndex` INTEGER NOT NULL, `baseValue` INTEGER NOT NULL, `multiplier` INTEGER NOT NULL, `isBust` INTEGER NOT NULL, `timestamp` INTEGER NOT NULL, FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_throws_matchId` ON `throws` (`matchId`)",
        "CREATE INDEX IF NOT EXISTS `index_throws_playerId` ON `throws` (`playerId`)",

        "CREATE TABLE IF NOT EXISTS `olympiads` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `name` TEXT NOT NULL, `createdAt` INTEGER NOT NULL, `eventDate` INTEGER NOT NULL)",

        "CREATE TABLE IF NOT EXISTS `olympiad_teams` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `olympiadId` INTEGER NOT NULL, `name` TEXT NOT NULL, `colorHex` TEXT NOT NULL, `orderPosition` INTEGER NOT NULL, FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_teams_olympiadId` ON `olympiad_teams` (`olympiadId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_team_members` (`teamId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, PRIMARY KEY(`teamId`, `playerId`), FOREIGN KEY(`teamId`) REFERENCES `olympiad_teams`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_team_members_teamId` ON `olympiad_team_members` (`teamId`)",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_team_members_playerId` ON `olympiad_team_members` (`playerId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_scores` (`teamId` INTEGER NOT NULL, `sport` TEXT NOT NULL, `value` REAL NOT NULL, PRIMARY KEY(`teamId`, `sport`), FOREIGN KEY(`teamId`) REFERENCES `olympiad_teams`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_scores_teamId` ON `olympiad_scores` (`teamId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_darts_matches` (`olympiadId` INTEGER NOT NULL, `matchId` INTEGER NOT NULL, PRIMARY KEY(`olympiadId`, `matchId`), FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_darts_matches_olympiadId` ON `olympiad_darts_matches` (`olympiadId`)",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_darts_matches_matchId` ON `olympiad_darts_matches` (`matchId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_matches` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `olympiadId` INTEGER NOT NULL, `sport` TEXT NOT NULL, `teamAId` INTEGER NOT NULL, `teamBId` INTEGER NOT NULL, `playedAt` INTEGER NOT NULL, FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`teamAId`) REFERENCES `olympiad_teams`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`teamBId`) REFERENCES `olympiad_teams`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_olympiadId` ON `olympiad_matches` (`olympiadId`)",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_teamAId` ON `olympiad_matches` (`teamAId`)",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_teamBId` ON `olympiad_matches` (`teamBId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_match_sets` (`matchId` INTEGER NOT NULL, `setIndex` INTEGER NOT NULL, `scoreA` INTEGER NOT NULL, `scoreB` INTEGER NOT NULL, PRIMARY KEY(`matchId`, `setIndex`), FOREIGN KEY(`matchId`) REFERENCES `olympiad_matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_match_sets_matchId` ON `olympiad_match_sets` (`matchId`)",

        "CREATE TABLE IF NOT EXISTS `olympiad_match_players` (`matchId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, `isTeamA` INTEGER NOT NULL, PRIMARY KEY(`matchId`, `playerId`), FOREIGN KEY(`matchId`) REFERENCES `olympiad_matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_match_players_matchId` ON `olympiad_match_players` (`matchId`)",
        "CREATE INDEX IF NOT EXISTS `index_olympiad_match_players_playerId` ON `olympiad_match_players` (`playerId`)",

        "CREATE TABLE IF NOT EXISTS `training_sessions` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `playerId` INTEGER NOT NULL, `kind` TEXT NOT NULL, `startedAt` INTEGER NOT NULL, `endedAt` INTEGER, `score` INTEGER NOT NULL, `dartsThrown` INTEGER NOT NULL, `pointsScored` INTEGER NOT NULL, `hits` INTEGER NOT NULL, `attempts` INTEGER NOT NULL, FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_training_sessions_playerId` ON `training_sessions` (`playerId`)",
    ];

    /// <summary>
    /// Amène la base de <paramref name="connection"/> au schéma version 9, quel que soit son état :
    /// fichier neuf (création), base Room v9 (rien à faire), base Room v1 à v8 (migrations).
    /// </summary>
    /// <exception cref="InvalidOperationException">La base vient d'une version plus récente que ce code.</exception>
    public static void EnsureLatest(SqliteConnection connection)
    {
        var version = ReadUserVersion(connection);
        if (version == Version) return;
        if (version > Version)
        {
            throw new InvalidOperationException(
                $"La base est en version {version}, plus récente que la version {Version} connue de cette app.");
        }

        using var transaction = connection.BeginTransaction();
        if (version == 0 && !HasTable(connection, "players"))
        {
            CreateLatest(connection);
        }
        else
        {
            // Une base à 0 qui porte déjà des tables n'a jamais été vue, mais on la traite comme une
            // v1 plutôt que de la refuser : toutes les migrations sont idempotentes.
            DartMigrations.Apply(connection, Math.Max(version, 1), Version);
        }
        Execute(connection, $"PRAGMA user_version = {Version}");
        transaction.Commit();
    }

    /// <summary>Crée toutes les tables et tous les index de la version 9. Sans effet sur ce qui existe déjà.</summary>
    public static void CreateLatest(SqliteConnection connection)
    {
        foreach (var statement in CreateStatements) Execute(connection, statement);
    }

    /// <summary>
    /// Le schéma de la toute première version de l'ancienne app : quatre tables, sans aucune des
    /// colonnes ajoutées depuis. Point de départ des migrations.
    /// </summary>
    private static readonly string[] Version1Statements =
    [
        "CREATE TABLE IF NOT EXISTS `players` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `name` TEXT NOT NULL, `avatarColorHex` TEXT NOT NULL, `createdAt` INTEGER NOT NULL)",
        "CREATE TABLE IF NOT EXISTS `matches` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `gameType` TEXT NOT NULL, `startingScore` INTEGER NOT NULL, `doubleOut` INTEGER NOT NULL, `status` TEXT NOT NULL, `winnerPlayerId` INTEGER, `createdAt` INTEGER NOT NULL, `endedAt` INTEGER)",
        "CREATE TABLE IF NOT EXISTS `match_players` (`matchId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, `orderPosition` INTEGER NOT NULL, `finalScore` INTEGER NOT NULL, `isWinner` INTEGER NOT NULL, PRIMARY KEY(`matchId`, `playerId`), FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_match_players_matchId` ON `match_players` (`matchId`)",
        "CREATE INDEX IF NOT EXISTS `index_match_players_playerId` ON `match_players` (`playerId`)",
        "CREATE TABLE IF NOT EXISTS `throws` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `matchId` INTEGER NOT NULL, `playerId` INTEGER NOT NULL, `legIndex` INTEGER NOT NULL, `turnIndex` INTEGER NOT NULL, `dartIndex` INTEGER NOT NULL, `baseValue` INTEGER NOT NULL, `multiplier` INTEGER NOT NULL, `isBust` INTEGER NOT NULL, `timestamp` INTEGER NOT NULL, FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE , FOREIGN KEY(`playerId`) REFERENCES `players`(`id`) ON UPDATE NO ACTION ON DELETE CASCADE )",
        "CREATE INDEX IF NOT EXISTS `index_throws_matchId` ON `throws` (`matchId`)",
        "CREATE INDEX IF NOT EXISTS `index_throws_playerId` ON `throws` (`playerId`)",
    ];

    /// <summary>
    /// Crée le schéma tel qu'un appareil l'a obtenu par mises à jour successives : la version 1, puis
    /// les migrations jusqu'à <paramref name="version"/>.
    ///
    /// La différence avec <see cref="CreateLatest"/> tient aux valeurs par défaut : une colonne ajoutée
    /// par migration en porte une, donc cette base-ci accepte l'export d'une version plus ancienne,
    /// qui ne cite pas les colonnes arrivées après lui. C'est elle qui reçoit un export à fusionner.
    /// Ne touche pas à <c>user_version</c>.
    /// </summary>
    public static void CreateLegacy(SqliteConnection connection, int version = Version)
    {
        foreach (var statement in Version1Statements) Execute(connection, statement);
        DartMigrations.Apply(connection, 1, version);
    }

    public static int ReadUserVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar() ?? 0);
    }

    public static bool HasTable(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", table);
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L) > 0;
    }

    /// <summary>Vrai si <paramref name="table"/> porte déjà une colonne <paramref name="column"/>,
    /// pour des migrations idempotentes.</summary>
    public static bool HasColumn(SqliteConnection connection, string table, string column)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(`{table}`)";
        using var reader = command.ExecuteReader();
        var nameIndex = reader.GetOrdinal("name");
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(nameIndex), column, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Exécute une instruction sans paramètre. Comme toute commande créée par la connexion,
    /// elle rejoint d'elle-même la transaction en cours.</summary>
    public static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
