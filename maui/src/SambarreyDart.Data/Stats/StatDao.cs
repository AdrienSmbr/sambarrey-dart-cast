using Microsoft.Data.Sqlite;

namespace SambarreyDart.Data.Stats;

/// <summary>
/// Les lectures de statistiques : le classement complet et le décompte des chiffres touchés.
///
/// Le SQL est celui de l'ancienne app, repris requête par requête sans rien y
/// changer : c'est lui qui fait foi pour l'écran Classement, le podium et la
/// page web publique. Lectures synchrones, mappeurs écrits à la main (iOS est
/// compilé AOT : ni ORM, ni réflexion).
/// </summary>
public sealed class StatDao
{
    /// <summary>
    /// L'instant d'une partie, pour la ranger dans le temps.
    ///
    /// <c>endedAt</c> fait foi, mais reste nul sur les parties reprises d'une base plus
    /// ancienne : sans repli sur la création, ces parties se retrouveraient toutes
    /// à la même date et casseraient l'ordre des séries.
    /// </summary>
    private const string MatchTime = "COALESCE(m.endedAt, m.createdAt)";

    /// <summary>
    /// Agrégat complet par joueur.
    ///
    /// Les « tours à vide » sont comptés en regroupant les lancers par volée
    /// (<c>matchId</c> + <c>turnIndex</c>) et en ne gardant que celles de 3 fléchettes dont
    /// aucune n'a eu d'effet : 0 point au X01, aucune cible touchée au Cricket,
    /// aucun chiffre de joueur touché au Killer.
    /// </summary>
    internal const string LeaderboardStatsSql = $"""
        SELECT
            p.id AS playerId,
            p.name AS name,
            p.avatarColorHex AS avatarColorHex,

            -- GÉNÉRAL
            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED') AS gamesPlayed,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND mp.isWinner = 1 AND m.status = 'COMPLETED') AS totalWins,

            -- Toutes modes confondus, parties en cours comprises : c'est un
            -- compteur de fléchettes lancées, pas un résultat.
            (SELECT COUNT(*) FROM throws t WHERE t.playerId = p.id) AS totalDarts,

            -- Série en cours : les parties gagnées depuis la dernière défaite.
            -- Sans défaite au compteur, ce sont toutes les victoires. Les
            -- fonctions de fenêtrage n'existant pas sur le SQLite embarqué
            -- (minSdk 24), la meilleure série historique, elle, n'est pas
            -- calculable ici : mieux vaut un chiffre juste qu'un chiffre de plus.
            (SELECT COUNT(*)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED' AND mp.isWinner = 1
               AND {MatchTime} > COALESCE((
                   SELECT MAX(COALESCE(m2.endedAt, m2.createdAt))
                   FROM match_players mp2 JOIN matches m2 ON mp2.matchId = m2.id
                   WHERE mp2.playerId = p.id AND m2.status = 'COMPLETED' AND mp2.isWinner = 0
               ), 0)) AS currentWinStreak,

            -- Le chiffre le plus souvent touché, tous jeux confondus. Les zéros
            -- sont écartés : « rien » n'est pas un chiffre du plateau. À égalité,
            -- le plus grand l'emporte : un départage arbitraire, mais stable,
            -- sans quoi les deux chiffres alterneraient d'un affichage à l'autre.
            COALESCE((
                SELECT t.baseValue FROM throws t
                WHERE t.playerId = p.id AND t.baseValue > 0
                GROUP BY t.baseValue
                ORDER BY COUNT(*) DESC, t.baseValue DESC
                LIMIT 1
            ), 0) AS favoriteNumber,

            COALESCE((
                SELECT COUNT(*) FROM throws t
                WHERE t.playerId = p.id AND t.baseValue > 0
                GROUP BY t.baseValue
                ORDER BY COUNT(*) DESC, t.baseValue DESC
                LIMIT 1
            ), 0) AS favoriteNumberHits,

            (SELECT COUNT(*) FROM throws t
             WHERE t.playerId = p.id AND t.baseValue = 25) AS bullHits,

            (SELECT COUNT(*) FROM throws t
             WHERE t.playerId = p.id AND t.baseValue = 25 AND t.multiplier = 2) AS doubleBullHits,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND mp.isWinner = 1 AND m.status = 'COMPLETED'
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01Wins,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND mp.isWinner = 1 AND m.status = 'COMPLETED'
               AND m.gameType IN ({StatModeFamilies.CricketTypes})) AS cricketWins,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND mp.isWinner = 1 AND m.status = 'COMPLETED'
               AND m.gameType IN ({StatModeFamilies.KillerTypes})) AS killerWins,

            -- X01 STATS
            -- Une volée bustée ne rapporte rien, et pas seulement pour la
            -- fléchette qui a fait dépasser : les deux précédentes sont
            -- annulées avec elle. Les compter gonflait la moyenne de points
            -- qui n'ont jamais été retirés du score.
            -- Regroupé par volée puis filtré sur `SUM(isBust) = 0`, exactement
            -- comme `bestTurnScore` plus bas : c'est la même question posée aux
            -- mêmes lignes (« cette volée a-t-elle compté ? »), et l'écrire de
            -- deux façons invitait à n'en corriger qu'une.
            COALESCE((
                SELECT SUM(turnTotal) FROM (
                    SELECT SUM(t.baseValue * t.multiplier) AS turnTotal
                    FROM throws t JOIN matches m ON t.matchId = m.id
                    WHERE t.playerId = p.id
                      AND m.gameType IN ({StatModeFamilies.X01Types})
                    GROUP BY t.matchId, t.turnIndex
                    HAVING SUM(t.isBust) = 0
                )
            ), 0) AS x01ScoredPoints,

            -- La meilleure fléchette vient forcément d'une volée qui a compté.
            -- Écarter la seule fléchette qui a fait dépasser ne suffisait pas :
            -- les deux précédentes sont annulées avec elle, et une carte
            -- pouvait afficher « meilleure fléchette 60 » au-dessus de
            -- « meilleure volée 0 » : deux chiffres qui se contredisent.
            COALESCE((
                SELECT MAX(t.baseValue * t.multiplier)
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id
                  AND m.gameType IN ({StatModeFamilies.X01Types})
                  AND NOT EXISTS (
                      SELECT 1 FROM throws b
                      WHERE b.matchId = t.matchId
                        AND b.playerId = t.playerId
                        AND b.turnIndex = t.turnIndex
                        AND b.isBust = 1
                  )
            ), 0) AS bestDartScore,

            -- La meilleure volée, la vraie : le total des 3 fléchettes.
            COALESCE((
                SELECT MAX(turnTotal) FROM (
                    SELECT SUM(t.baseValue * t.multiplier) AS turnTotal
                    FROM throws t JOIN matches m ON t.matchId = m.id
                    WHERE t.playerId = p.id
                      AND m.gameType IN ({StatModeFamilies.X01Types})
                    GROUP BY t.matchId, t.turnIndex
                    HAVING SUM(t.isBust) = 0
                )
            ), 0) AS bestTurnScore,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01TotalThrows,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.baseValue = 0
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01ZeroThrows,

            -- Triples, doubles et ratés comptent ce qui a été *touché*, buste
            -- compris : ils décrivent le lancer, pas le score. Les points et les
            -- moyennes, eux, ignorent les volées bustées : deux familles de
            -- chiffres, deux lectures, et chacune reste cohérente avec elle-même.
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.multiplier = 3
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01TripleCount,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.multiplier = 2
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01DoubleCount,

            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id
                  AND m.gameType IN ({StatModeFamilies.X01Types})
                GROUP BY t.matchId, t.turnIndex
                HAVING COUNT(*) >= 3 AND SUM(t.baseValue * t.multiplier) = 0
            )) AS x01EmptyTurns,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.isBust = 1
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01Busts,

            -- Les grosses volées, comptées sur le total réellement encaissé :
            -- une volée bustée ne compte pas, elle n'a rien retiré au score.
            -- Pas de condition sur les 3 fléchettes : une volée qui finit la
            -- partie en deux reste la volée qu'on a faite.
            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id AND m.gameType IN ({StatModeFamilies.X01Types})
                GROUP BY t.matchId, t.turnIndex
                HAVING SUM(t.isBust) = 0 AND SUM(t.baseValue * t.multiplier) >= 100
            )) AS x01Turns100Plus,

            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id AND m.gameType IN ({StatModeFamilies.X01Types})
                GROUP BY t.matchId, t.turnIndex
                HAVING SUM(t.isBust) = 0 AND SUM(t.baseValue * t.multiplier) >= 140
            )) AS x01Turns140Plus,

            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id AND m.gameType IN ({StatModeFamilies.X01Types})
                GROUP BY t.matchId, t.turnIndex
                HAVING SUM(t.isBust) = 0 AND SUM(t.baseValue * t.multiplier) = 180
            )) AS x01Turns180,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.baseValue = 20 AND t.multiplier = 3
               AND m.gameType IN ({StatModeFamilies.X01Types})) AS x01TripleTwenty,

            -- Le checkout : la volée qui a fini une partie gagnée. C'est donc la
            -- dernière volée du joueur dans cette partie, et seulement dans
            -- celles qu'il a gagnées : la dernière volée d'une partie perdue
            -- n'a rien fini du tout.
            COALESCE((
                SELECT MAX(turnTotal) FROM (
                    SELECT SUM(t.baseValue * t.multiplier) AS turnTotal
                    FROM throws t
                    JOIN matches m ON t.matchId = m.id
                    JOIN match_players mp ON mp.matchId = t.matchId AND mp.playerId = t.playerId
                    WHERE t.playerId = p.id
                      AND mp.isWinner = 1 AND m.status = 'COMPLETED'
                      AND m.gameType IN ({StatModeFamilies.X01Types})
                      AND t.turnIndex = (
                          SELECT MAX(t2.turnIndex) FROM throws t2
                          WHERE t2.matchId = t.matchId AND t2.playerId = t.playerId
                      )
                    GROUP BY t.matchId
                    HAVING SUM(t.isBust) = 0
                )
            ), 0) AS x01BestCheckout,

            -- Le moins de fléchettes ayant suffi à gagner. 301 et 501 sont
            -- comptés ensemble : c'est un record personnel, pas une comparaison
            -- entre deux formats.
            COALESCE((
                SELECT MIN(dartCount) FROM (
                    SELECT COUNT(*) AS dartCount
                    FROM throws t
                    JOIN matches m ON t.matchId = m.id
                    JOIN match_players mp ON mp.matchId = t.matchId AND mp.playerId = t.playerId
                    WHERE t.playerId = p.id
                      AND mp.isWinner = 1 AND m.status = 'COMPLETED'
                      AND m.gameType IN ({StatModeFamilies.X01Types})
                    GROUP BY t.matchId
                )
            ), 0) AS x01FastestWinDarts,

            -- CRICKET STATS
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id
               AND m.gameType IN ({StatModeFamilies.CricketTypes})) AS cricketTotalHits,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.multiplier = 3
               AND m.gameType IN ({StatModeFamilies.CricketTypes})) AS cricketTriples,

            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.multiplier = 2
               AND m.gameType IN ({StatModeFamilies.CricketTypes})) AS cricketDoubles,

            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id
                  AND m.gameType IN ({StatModeFamilies.CricketTypes})
                GROUP BY t.matchId, t.turnIndex
                HAVING COUNT(*) >= 3
                   AND SUM(CASE WHEN t.baseValue IN (15,16,17,18,19,20,25) THEN 1 ELSE 0 END) = 0
            )) AS cricketEmptyTurns,

            -- Comptées une à une, plus déduites des volées à vide : une volée
            -- peut très bien contenir une cible et deux fléchettes perdues,
            -- que l'ancien calcul créditait toutes les trois.
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.baseValue IN (15,16,17,18,19,20,25)
               AND m.gameType IN ({StatModeFamilies.CricketTypes})) AS cricketUsefulHits,

            -- La cible favorite se cherche parmi les sept du Cricket, et non
            -- parmi tous les chiffres : au Cricket, toucher le 7 n'est pas une
            -- préférence, c'est une fléchette perdue.
            COALESCE((
                SELECT t.baseValue FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id AND t.baseValue IN (15,16,17,18,19,20,25)
                  AND m.gameType IN ({StatModeFamilies.CricketTypes})
                GROUP BY t.baseValue
                ORDER BY COUNT(*) DESC, t.baseValue DESC
                LIMIT 1
            ), 0) AS cricketFavoriteTarget,

            COALESCE((
                SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id AND t.baseValue IN (15,16,17,18,19,20,25)
                  AND m.gameType IN ({StatModeFamilies.CricketTypes})
                GROUP BY t.baseValue
                ORDER BY COUNT(*) DESC, t.baseValue DESC
                LIMIT 1
            ), 0) AS cricketFavoriteTargetHits,

            -- KILLER STATS
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id
               AND m.gameType IN ({StatModeFamilies.KillerTypes})) AS killerTotalThrows,

            (SELECT COUNT(*) FROM (
                SELECT t.matchId, t.turnIndex
                FROM throws t JOIN matches m ON t.matchId = m.id
                WHERE t.playerId = p.id
                  AND m.gameType IN ({StatModeFamilies.KillerTypes})
                GROUP BY t.matchId, t.turnIndex
                HAVING COUNT(*) >= 3
                   AND SUM(
                        CASE WHEN t.baseValue IN (
                            SELECT mp.killerTargetNumber FROM match_players mp
                            WHERE mp.matchId = t.matchId AND mp.killerTargetNumber > 0
                        ) THEN 1 ELSE 0 END
                   ) = 0
            )) AS killerEmptyTurns,

            -- Figées à la clôture de chaque partie : le rejeu seul sait qui
            -- lançait quand quelqu'un est tombé, et il s'arrête au lancer
            -- gagnant (voir ReplayResult.eliminationsByPlayer).
            COALESCE((
                SELECT SUM(mp.killerEliminations)
                FROM match_players mp JOIN matches m ON mp.matchId = m.id
                WHERE mp.playerId = p.id AND m.status = 'COMPLETED'
                  AND m.gameType IN ({StatModeFamilies.KillerTypes})
            ), 0) AS killerEliminations,

            (SELECT COUNT(*)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED' AND mp.wasEliminated = 1
               AND m.gameType IN ({StatModeFamilies.KillerTypes})) AS killerTimesEliminated,

            -- Son propre chiffre : au compétitif c'est ce qui soigne, au Killer
            -- classique ce qui fait devenir tueur. Dans les deux cas, la
            -- fléchette la plus utile de la partie.
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.baseValue > 0
               AND m.gameType IN ({StatModeFamilies.KillerTypes})
               AND t.baseValue = (
                   SELECT mp.killerTargetNumber FROM match_players mp
                   WHERE mp.matchId = t.matchId AND mp.playerId = t.playerId
               )) AS killerOwnHits,

            -- Le chiffre d'un autre joueur de la même partie. Le sien est exclu
            -- explicitement : sans ça il serait compté deux fois, ici et
            -- au-dessus, et le total dépasserait le nombre de fléchettes lancées.
            (SELECT COUNT(*) FROM throws t JOIN matches m ON t.matchId = m.id
             WHERE t.playerId = p.id AND t.baseValue > 0
               AND m.gameType IN ({StatModeFamilies.KillerTypes})
               AND t.baseValue IN (
                   SELECT mp.killerTargetNumber FROM match_players mp
                   WHERE mp.matchId = t.matchId AND mp.killerTargetNumber > 0
               )
               AND t.baseValue <> COALESCE((
                   SELECT mp.killerTargetNumber FROM match_players mp
                   WHERE mp.matchId = t.matchId AND mp.playerId = t.playerId
               ), 0)) AS killerHitsOnOpponents,

            -- PODIUM
            -- On compte des parties, pas des lignes, exactement comme
            -- `totalWins` : le podium affiche `firstPlaces` sous le libellé
            -- « victoires » et la fiche affiche `totalWins` sous le même mot.
            -- Deux façons de compter, et le même joueur porterait deux nombres
            -- différents sur deux écrans voisins.
            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED' AND mp.finalRank = 1) AS firstPlaces,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED' AND mp.finalRank = 2) AS secondPlaces,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED' AND mp.finalRank = 3) AS thirdPlaces,

            -- DUO
            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED'
               AND m.gameType IN ({StatModeFamilies.TeamTypes})) AS duoGamesPlayed,

            (SELECT COUNT(DISTINCT mp.matchId)
             FROM match_players mp JOIN matches m ON mp.matchId = m.id
             WHERE mp.playerId = p.id AND mp.isWinner = 1 AND m.status = 'COMPLETED'
               AND m.gameType IN ({StatModeFamilies.TeamTypes})) AS duoWins,

            -- Coéquipiers : même partie, même numéro d'équipe, joueur différent.
            (SELECT COUNT(DISTINCT mate.playerId)
             FROM match_players mp
             JOIN matches m ON mp.matchId = m.id
             JOIN match_players mate
               ON mate.matchId = mp.matchId
              AND mate.teamNumber = mp.teamNumber
              AND mate.playerId <> mp.playerId
             WHERE mp.playerId = p.id AND m.status = 'COMPLETED'
               AND mp.teamNumber > 0
               AND m.gameType IN ({StatModeFamilies.TeamTypes})) AS duoPartners

        FROM players p
        -- Gagner passe avant tout ; à égalité de victoires, c'est le score de
        -- podium qui départage (3 points la 1re place, 2 la 2e, 1 la 3e), et
        -- non la seule 2e place : deux troisièmes valent mieux qu'une.
        -- Le nom en dernier recours : sans lui, deux joueurs au bilan identique
        -- s'échangent leurs places d'une lecture à l'autre, SQLite ne garantissant
        -- aucun ordre entre lignes ex æquo. Sur le podium, ça se voit.
        ORDER BY firstPlaces DESC,
                 (firstPlaces * 3 + secondPlaces * 2 + thirdPlaces) DESC,
                 gamesPlayed DESC,
                 p.name COLLATE NOCASE ASC
        """;

    /// <summary>
    /// Le décompte par chiffre, joueur par joueur.
    ///
    /// Rendu brut et non trié par joueur : c'est l'appelant qui décide combien
    /// de chiffres il montre, et la même liste sert au palmarès de la fiche
    /// comme à la page web. Les zéros sont écartés : une fléchette hors cible
    /// n'est pas un chiffre joué.
    /// </summary>
    internal const string NumberHitsSql = """
        SELECT t.playerId AS playerId, t.baseValue AS baseValue, COUNT(*) AS hits
        FROM throws t
        WHERE t.baseValue > 0
        GROUP BY t.playerId, t.baseValue
        ORDER BY hits DESC, t.baseValue DESC
        """;

    private readonly SqliteConnection _connection;

    public StatDao(SqliteConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    public StatDao(DartDatabase database)
        : this((database ?? throw new ArgumentNullException(nameof(database))).Connection)
    {
    }

    /// <summary>Le classement, un agrégat par joueur, déjà trié (voir l'<c>ORDER BY</c> de la requête).</summary>
    public IReadOnlyList<PlayerStatAggregate> GetLeaderboardStats()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = LeaderboardStatsSql;

        using var reader = command.ExecuteReader();
        var ordinals = new LeaderboardOrdinals(reader);
        var rows = new List<PlayerStatAggregate>();
        while (reader.Read())
        {
            rows.Add(ordinals.Map(reader));
        }

        return rows;
    }

    /// <summary>Le décompte des chiffres touchés, du plus touché au moins touché, tous joueurs mêlés.</summary>
    public IReadOnlyList<PlayerNumberHits> GetNumberHits()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = NumberHitsSql;

        using var reader = command.ExecuteReader();
        var playerId = reader.GetOrdinal("playerId");
        var baseValue = reader.GetOrdinal("baseValue");
        var hits = reader.GetOrdinal("hits");

        var rows = new List<PlayerNumberHits>();
        while (reader.Read())
        {
            rows.Add(new PlayerNumberHits(
                reader.GetInt64(playerId),
                reader.GetInt32(baseValue),
                reader.GetInt32(hits)));
        }

        return rows;
    }

    /// <summary>
    /// Position de chaque colonne du classement, résolue une fois par lecture et par nom :
    /// déplacer une sous-requête dans le SQL ne décale ainsi aucune statistique.
    /// </summary>
    private readonly struct LeaderboardOrdinals
    {
        private readonly int _playerId;
        private readonly int _name;
        private readonly int _avatarColorHex;
        private readonly int _gamesPlayed;
        private readonly int _totalWins;
        private readonly int _totalDarts;
        private readonly int _currentWinStreak;
        private readonly int _favoriteNumber;
        private readonly int _favoriteNumberHits;
        private readonly int _bullHits;
        private readonly int _doubleBullHits;
        private readonly int _x01Wins;
        private readonly int _cricketWins;
        private readonly int _killerWins;
        private readonly int _x01ScoredPoints;
        private readonly int _bestDartScore;
        private readonly int _bestTurnScore;
        private readonly int _x01TotalThrows;
        private readonly int _x01ZeroThrows;
        private readonly int _x01TripleCount;
        private readonly int _x01DoubleCount;
        private readonly int _x01EmptyTurns;
        private readonly int _x01Busts;
        private readonly int _x01Turns100Plus;
        private readonly int _x01Turns140Plus;
        private readonly int _x01Turns180;
        private readonly int _x01TripleTwenty;
        private readonly int _x01BestCheckout;
        private readonly int _x01FastestWinDarts;
        private readonly int _cricketTotalHits;
        private readonly int _cricketTriples;
        private readonly int _cricketDoubles;
        private readonly int _cricketEmptyTurns;
        private readonly int _cricketUsefulHits;
        private readonly int _cricketFavoriteTarget;
        private readonly int _cricketFavoriteTargetHits;
        private readonly int _killerTotalThrows;
        private readonly int _killerEmptyTurns;
        private readonly int _killerEliminations;
        private readonly int _killerTimesEliminated;
        private readonly int _killerOwnHits;
        private readonly int _killerHitsOnOpponents;
        private readonly int _firstPlaces;
        private readonly int _secondPlaces;
        private readonly int _thirdPlaces;
        private readonly int _duoGamesPlayed;
        private readonly int _duoWins;
        private readonly int _duoPartners;

        public LeaderboardOrdinals(SqliteDataReader reader)
        {
            _playerId = reader.GetOrdinal("playerId");
            _name = reader.GetOrdinal("name");
            _avatarColorHex = reader.GetOrdinal("avatarColorHex");
            _gamesPlayed = reader.GetOrdinal("gamesPlayed");
            _totalWins = reader.GetOrdinal("totalWins");
            _totalDarts = reader.GetOrdinal("totalDarts");
            _currentWinStreak = reader.GetOrdinal("currentWinStreak");
            _favoriteNumber = reader.GetOrdinal("favoriteNumber");
            _favoriteNumberHits = reader.GetOrdinal("favoriteNumberHits");
            _bullHits = reader.GetOrdinal("bullHits");
            _doubleBullHits = reader.GetOrdinal("doubleBullHits");
            _x01Wins = reader.GetOrdinal("x01Wins");
            _cricketWins = reader.GetOrdinal("cricketWins");
            _killerWins = reader.GetOrdinal("killerWins");
            _x01ScoredPoints = reader.GetOrdinal("x01ScoredPoints");
            _bestDartScore = reader.GetOrdinal("bestDartScore");
            _bestTurnScore = reader.GetOrdinal("bestTurnScore");
            _x01TotalThrows = reader.GetOrdinal("x01TotalThrows");
            _x01ZeroThrows = reader.GetOrdinal("x01ZeroThrows");
            _x01TripleCount = reader.GetOrdinal("x01TripleCount");
            _x01DoubleCount = reader.GetOrdinal("x01DoubleCount");
            _x01EmptyTurns = reader.GetOrdinal("x01EmptyTurns");
            _x01Busts = reader.GetOrdinal("x01Busts");
            _x01Turns100Plus = reader.GetOrdinal("x01Turns100Plus");
            _x01Turns140Plus = reader.GetOrdinal("x01Turns140Plus");
            _x01Turns180 = reader.GetOrdinal("x01Turns180");
            _x01TripleTwenty = reader.GetOrdinal("x01TripleTwenty");
            _x01BestCheckout = reader.GetOrdinal("x01BestCheckout");
            _x01FastestWinDarts = reader.GetOrdinal("x01FastestWinDarts");
            _cricketTotalHits = reader.GetOrdinal("cricketTotalHits");
            _cricketTriples = reader.GetOrdinal("cricketTriples");
            _cricketDoubles = reader.GetOrdinal("cricketDoubles");
            _cricketEmptyTurns = reader.GetOrdinal("cricketEmptyTurns");
            _cricketUsefulHits = reader.GetOrdinal("cricketUsefulHits");
            _cricketFavoriteTarget = reader.GetOrdinal("cricketFavoriteTarget");
            _cricketFavoriteTargetHits = reader.GetOrdinal("cricketFavoriteTargetHits");
            _killerTotalThrows = reader.GetOrdinal("killerTotalThrows");
            _killerEmptyTurns = reader.GetOrdinal("killerEmptyTurns");
            _killerEliminations = reader.GetOrdinal("killerEliminations");
            _killerTimesEliminated = reader.GetOrdinal("killerTimesEliminated");
            _killerOwnHits = reader.GetOrdinal("killerOwnHits");
            _killerHitsOnOpponents = reader.GetOrdinal("killerHitsOnOpponents");
            _firstPlaces = reader.GetOrdinal("firstPlaces");
            _secondPlaces = reader.GetOrdinal("secondPlaces");
            _thirdPlaces = reader.GetOrdinal("thirdPlaces");
            _duoGamesPlayed = reader.GetOrdinal("duoGamesPlayed");
            _duoWins = reader.GetOrdinal("duoWins");
            _duoPartners = reader.GetOrdinal("duoPartners");
        }

        public PlayerStatAggregate Map(SqliteDataReader reader) => new()
        {
            PlayerId = reader.GetInt64(_playerId),
            Name = reader.GetString(_name),
            AvatarColorHex = reader.GetString(_avatarColorHex),
            GamesPlayed = reader.GetInt32(_gamesPlayed),
            TotalWins = reader.GetInt32(_totalWins),
            TotalDarts = reader.GetInt32(_totalDarts),
            CurrentWinStreak = reader.GetInt32(_currentWinStreak),
            FavoriteNumber = reader.GetInt32(_favoriteNumber),
            FavoriteNumberHits = reader.GetInt32(_favoriteNumberHits),
            BullHits = reader.GetInt32(_bullHits),
            DoubleBullHits = reader.GetInt32(_doubleBullHits),
            X01Wins = reader.GetInt32(_x01Wins),
            CricketWins = reader.GetInt32(_cricketWins),
            KillerWins = reader.GetInt32(_killerWins),
            X01ScoredPoints = reader.GetInt32(_x01ScoredPoints),
            BestDartScore = reader.GetInt32(_bestDartScore),
            BestTurnScore = reader.GetInt32(_bestTurnScore),
            X01TotalThrows = reader.GetInt32(_x01TotalThrows),
            X01ZeroThrows = reader.GetInt32(_x01ZeroThrows),
            X01TripleCount = reader.GetInt32(_x01TripleCount),
            X01DoubleCount = reader.GetInt32(_x01DoubleCount),
            X01EmptyTurns = reader.GetInt32(_x01EmptyTurns),
            X01Busts = reader.GetInt32(_x01Busts),
            X01Turns100Plus = reader.GetInt32(_x01Turns100Plus),
            X01Turns140Plus = reader.GetInt32(_x01Turns140Plus),
            X01Turns180 = reader.GetInt32(_x01Turns180),
            X01TripleTwenty = reader.GetInt32(_x01TripleTwenty),
            X01BestCheckout = reader.GetInt32(_x01BestCheckout),
            X01FastestWinDarts = reader.GetInt32(_x01FastestWinDarts),
            CricketTotalHits = reader.GetInt32(_cricketTotalHits),
            CricketTriples = reader.GetInt32(_cricketTriples),
            CricketDoubles = reader.GetInt32(_cricketDoubles),
            CricketEmptyTurns = reader.GetInt32(_cricketEmptyTurns),
            CricketUsefulHits = reader.GetInt32(_cricketUsefulHits),
            CricketFavoriteTarget = reader.GetInt32(_cricketFavoriteTarget),
            CricketFavoriteTargetHits = reader.GetInt32(_cricketFavoriteTargetHits),
            KillerTotalThrows = reader.GetInt32(_killerTotalThrows),
            KillerEmptyTurns = reader.GetInt32(_killerEmptyTurns),
            KillerEliminations = reader.GetInt32(_killerEliminations),
            KillerTimesEliminated = reader.GetInt32(_killerTimesEliminated),
            KillerOwnHits = reader.GetInt32(_killerOwnHits),
            KillerHitsOnOpponents = reader.GetInt32(_killerHitsOnOpponents),
            FirstPlaces = reader.GetInt32(_firstPlaces),
            SecondPlaces = reader.GetInt32(_secondPlaces),
            ThirdPlaces = reader.GetInt32(_thirdPlaces),
            DuoGamesPlayed = reader.GetInt32(_duoGamesPlayed),
            DuoWins = reader.GetInt32(_duoWins),
            DuoPartners = reader.GetInt32(_duoPartners),
        };
    }
}
