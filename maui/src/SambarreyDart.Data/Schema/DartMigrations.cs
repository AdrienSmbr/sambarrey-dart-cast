using Microsoft.Data.Sqlite;

namespace SambarreyDart.Data.Schema;

/// <summary>
/// Les migrations de l'ancienne app (<c>AppDatabase.kt</c>, versions 1 à 9), reprises à l'identique.
///
/// Elles ne servent plus à faire évoluer cette app, mais à ouvrir une base copiée depuis un appareil
/// resté sur une version plus ancienne. Elles sont toutes additives : une base déjà remplie les
/// traverse sans rien perdre. Chacune est idempotente (colonne ajoutée seulement si elle manque).
/// </summary>
internal static class DartMigrations
{
    /// <summary>Applique les migrations de <paramref name="fromVersion"/> à <paramref name="toVersion"/>.</summary>
    public static void Apply(SqliteConnection connection, SqliteTransaction? transaction, int fromVersion, int toVersion)
    {
        for (var version = fromVersion; version < toVersion; version++)
        {
            switch (version)
            {
                case 1: Migrate1To2(connection, transaction); break;
                case 2: Migrate2To3(connection, transaction); break;
                case 3: Migrate3To4(connection, transaction); break;
                case 4: Migrate4To5(connection, transaction); break;
                case 5: Migrate5To6(connection, transaction); break;
                case 6: Migrate6To7(connection, transaction); break;
                case 7: Migrate7To8(connection, transaction); break;
                case 8: Migrate8To9(connection, transaction); break;
                default: throw new InvalidOperationException($"Aucune migration depuis la version {version}.");
            }
        }
    }

    private static void AddColumnIfMissing(
        SqliteConnection connection, SqliteTransaction? transaction, string table, string column, string definition)
    {
        if (DartSchema.HasColumn(connection, table, column, transaction)) return;
        DartSchema.Execute(connection, $"ALTER TABLE {table} ADD COLUMN {column} {definition}", transaction);
    }

    /// <summary>v2 : le chiffre tiré au Killer est désormais persisté sur match_players.</summary>
    private static void Migrate1To2(SqliteConnection connection, SqliteTransaction? transaction) =>
        AddColumnIfMissing(connection, transaction, "match_players", "killerTargetNumber", "INTEGER NOT NULL DEFAULT 0");

    /// <summary>v3 : phrase d'annonce vocale personnalisée par joueur.</summary>
    private static void Migrate2To3(SqliteConnection connection, SqliteTransaction? transaction) =>
        AddColumnIfMissing(connection, transaction, "players", "turnAnnouncement", "TEXT");

    /// <summary>v4 : composition des équipes pour les modes 301/Cricket en équipe.</summary>
    private static void Migrate3To4(SqliteConnection connection, SqliteTransaction? transaction) =>
        AddColumnIfMissing(connection, transaction, "match_players", "teamNumber", "INTEGER NOT NULL DEFAULT 0");

    /// <summary>v5 : place finale de chaque joueur, pour le podium du classement.</summary>
    private static void Migrate4To5(SqliteConnection connection, SqliteTransaction? transaction) =>
        AddColumnIfMissing(connection, transaction, "match_players", "finalRank", "INTEGER NOT NULL DEFAULT 0");

    /// <summary>
    /// v6 : éliminations du Killer, et rattrapage des places manquantes.
    ///
    /// <c>finalRank</c> est arrivé en v5 avec un défaut à 0 : toutes les parties terminées avant cette
    /// version portent donc 0 pour tout le monde, y compris leurs vainqueurs. Le podium comptant les
    /// <c>finalRank = 1</c>, ces victoires étaient invisibles au classement. On ne peut pas reconstituer
    /// les 2e et 3e places sans rejouer les parties, mais la première se déduit de <c>isWinner</c>, qui,
    /// lui, a toujours été renseigné.
    /// </summary>
    private static void Migrate5To6(SqliteConnection connection, SqliteTransaction? transaction)
    {
        AddColumnIfMissing(connection, transaction, "match_players", "killerEliminations", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "match_players", "wasEliminated", "INTEGER NOT NULL DEFAULT 0");
        DartSchema.Execute(
            connection,
            """
            UPDATE match_players SET finalRank = 1
            WHERE isWinner = 1 AND finalRank = 0
              AND matchId IN (SELECT id FROM matches WHERE status = 'COMPLETED')
            """,
            transaction);
    }

    /// <summary>v7 : l'olympiade (ses équipes, leur composition, leurs scores). Cinq tables neuves,
    /// aucune touche aux quatre existantes.</summary>
    private static void Migrate6To7(SqliteConnection connection, SqliteTransaction? transaction)
    {
        string[] statements =
        [
            """
            CREATE TABLE IF NOT EXISTS `olympiads` (
                `id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,
                `name` TEXT NOT NULL,
                `createdAt` INTEGER NOT NULL
            )
            """,
            """
            CREATE TABLE IF NOT EXISTS `olympiad_teams` (
                `id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,
                `olympiadId` INTEGER NOT NULL,
                `name` TEXT NOT NULL,
                `colorHex` TEXT NOT NULL,
                `orderPosition` INTEGER NOT NULL,
                FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_teams_olympiadId` ON `olympiad_teams` (`olympiadId`)",
            """
            CREATE TABLE IF NOT EXISTS `olympiad_team_members` (
                `teamId` INTEGER NOT NULL,
                `playerId` INTEGER NOT NULL,
                PRIMARY KEY(`teamId`, `playerId`),
                FOREIGN KEY(`teamId`) REFERENCES `olympiad_teams`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(`playerId`) REFERENCES `players`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_team_members_teamId` ON `olympiad_team_members` (`teamId`)",
            "CREATE INDEX IF NOT EXISTS `index_olympiad_team_members_playerId` ON `olympiad_team_members` (`playerId`)",
            """
            CREATE TABLE IF NOT EXISTS `olympiad_scores` (
                `teamId` INTEGER NOT NULL,
                `sport` TEXT NOT NULL,
                `value` REAL NOT NULL,
                PRIMARY KEY(`teamId`, `sport`),
                FOREIGN KEY(`teamId`) REFERENCES `olympiad_teams`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_scores_teamId` ON `olympiad_scores` (`teamId`)",
            """
            CREATE TABLE IF NOT EXISTS `olympiad_darts_matches` (
                `olympiadId` INTEGER NOT NULL,
                `matchId` INTEGER NOT NULL,
                PRIMARY KEY(`olympiadId`, `matchId`),
                FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(`matchId`) REFERENCES `matches`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_darts_matches_olympiadId` ON `olympiad_darts_matches` (`olympiadId`)",
            "CREATE INDEX IF NOT EXISTS `index_olympiad_darts_matches_matchId` ON `olympiad_darts_matches` (`matchId`)",
        ];
        foreach (var statement in statements) DartSchema.Execute(connection, statement, transaction);
    }

    /// <summary>
    /// v8 : les rencontres de l'olympiade, et la date de l'événement.
    ///
    /// Le ping-pong, le volley et le baby-foot ne se notent pas d'un score par équipe mais match par
    /// match, d'où trois tables de plus. La date est ajoutée en colonne : <c>createdAt</c> dit quand la
    /// fiche a été créée, pas quand on a joué. Les olympiades déjà enregistrées reprennent leur date de
    /// création, faute de mieux.
    /// </summary>
    private static void Migrate7To8(SqliteConnection connection, SqliteTransaction? transaction)
    {
        // `eventDate` a été ajoutée deux fois côté code pendant la mise au point de l'olympiade : une
        // première fois dans un brouillon de la migration 6 vers 7, avant d'être déplacée ici. Un
        // appareil qui a installé ce brouillon porte déjà la colonne à son arrivée en v8 ; d'où la
        // vérification, pour rester idempotent quel que soit le chemin déjà parcouru par la base.
        if (!DartSchema.HasColumn(connection, "olympiads", "eventDate", transaction))
        {
            DartSchema.Execute(connection, "ALTER TABLE olympiads ADD COLUMN eventDate INTEGER NOT NULL DEFAULT 0", transaction);
            DartSchema.Execute(connection, "UPDATE olympiads SET eventDate = createdAt", transaction);
        }

        string[] statements =
        [
            """
            CREATE TABLE IF NOT EXISTS `olympiad_matches` (
                `id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,
                `olympiadId` INTEGER NOT NULL,
                `sport` TEXT NOT NULL,
                `teamAId` INTEGER NOT NULL,
                `teamBId` INTEGER NOT NULL,
                `playedAt` INTEGER NOT NULL,
                FOREIGN KEY(`olympiadId`) REFERENCES `olympiads`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(`teamAId`) REFERENCES `olympiad_teams`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(`teamBId`) REFERENCES `olympiad_teams`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_olympiadId` ON `olympiad_matches` (`olympiadId`)",
            "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_teamAId` ON `olympiad_matches` (`teamAId`)",
            "CREATE INDEX IF NOT EXISTS `index_olympiad_matches_teamBId` ON `olympiad_matches` (`teamBId`)",
            """
            CREATE TABLE IF NOT EXISTS `olympiad_match_sets` (
                `matchId` INTEGER NOT NULL,
                `setIndex` INTEGER NOT NULL,
                `scoreA` INTEGER NOT NULL,
                `scoreB` INTEGER NOT NULL,
                PRIMARY KEY(`matchId`, `setIndex`),
                FOREIGN KEY(`matchId`) REFERENCES `olympiad_matches`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_match_sets_matchId` ON `olympiad_match_sets` (`matchId`)",
            """
            CREATE TABLE IF NOT EXISTS `olympiad_match_players` (
                `matchId` INTEGER NOT NULL,
                `playerId` INTEGER NOT NULL,
                `isTeamA` INTEGER NOT NULL,
                PRIMARY KEY(`matchId`, `playerId`),
                FOREIGN KEY(`matchId`) REFERENCES `olympiad_matches`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(`playerId`) REFERENCES `players`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            "CREATE INDEX IF NOT EXISTS `index_olympiad_match_players_matchId` ON `olympiad_match_players` (`matchId`)",
            "CREATE INDEX IF NOT EXISTS `index_olympiad_match_players_playerId` ON `olympiad_match_players` (`playerId`)",
        ];
        foreach (var statement in statements) DartSchema.Execute(connection, statement, transaction);
    }

    /// <summary>v9 : les séances d'entraînement solo. Une table neuve ; <c>endedAt</c> est nullable
    /// (une séance abandonnée reste en base sans compter dans les records).</summary>
    private static void Migrate8To9(SqliteConnection connection, SqliteTransaction? transaction)
    {
        DartSchema.Execute(
            connection,
            """
            CREATE TABLE IF NOT EXISTS `training_sessions` (
                `id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,
                `playerId` INTEGER NOT NULL,
                `kind` TEXT NOT NULL,
                `startedAt` INTEGER NOT NULL,
                `endedAt` INTEGER,
                `score` INTEGER NOT NULL,
                `dartsThrown` INTEGER NOT NULL,
                `pointsScored` INTEGER NOT NULL,
                `hits` INTEGER NOT NULL,
                `attempts` INTEGER NOT NULL,
                FOREIGN KEY(`playerId`) REFERENCES `players`(`id`)
                    ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """,
            transaction);
        DartSchema.Execute(
            connection,
            "CREATE INDEX IF NOT EXISTS `index_training_sessions_playerId` ON `training_sessions` (`playerId`)",
            transaction);
    }
}
