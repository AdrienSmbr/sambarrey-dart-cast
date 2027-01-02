using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;
using static SambarreyDart.Data.SqliteExtensions;

namespace SambarreyDart.Data.Transfer;

/// <summary>
/// Fusionne le contenu d'une base source dans la base de l'app, sans rien écraser.
///
/// Les identifiants de la source ne valent rien ici (les deux appareils ont numéroté chacun de leur
/// côté) : tout est réinséré sous de nouveaux identifiants, et chaque référence suit.
///
/// - Un joueur est rapproché par les parties que les deux bases ont en commun, puis par son nom normalisé
///   (<see cref="PlayerNames.Normalize"/>) ; sinon créé.
/// - Une partie déjà présente (voir <see cref="SharedMatches"/>) n'est pas réimportée, même si l'un de ses
///   joueurs a été renommé ou supprimé ici. Un joueur supprimé y reprend sa place, avec ses lancers.
/// - Une olympiade déjà présente (même date de création, même nom) non plus, ni une séance
///   d'entraînement (même joueur, même exercice, même début).
///
/// Rejouer la même fusion ne duplique donc rien, et ce qui a été joué ici entre-temps reste intact.
/// Les deux bases doivent être au schéma version 9. À appeler dans une transaction sur la cible.
/// </summary>
internal static class DatabaseMerger
{
    public static MergeResult Merge(SqliteConnection source, SqliteConnection target, IProgress<double>? progress = null)
    {
        var counters = new Counters();
        var shared = SharedMatches.Find(source, target);
        var playerIds = MergePlayers(source, target, shared.Players, counters);
        var matchIds = MergeMatches(source, target, shared.Matches, playerIds, counters, progress);
        MergeOlympiads(source, target, playerIds, matchIds, counters);
        MergeTrainingSessions(source, target, playerIds, counters);

        return new MergeResult
        {
            PlayersCreated = counters.PlayersCreated,
            PlayersMatched = counters.PlayersMatched,
            MatchesAdded = counters.MatchesAdded,
            MatchesSkipped = counters.MatchesSkipped,
            ThrowsAdded = counters.ThrowsAdded,
            OlympiadsAdded = counters.OlympiadsAdded,
            OlympiadsSkipped = counters.OlympiadsSkipped,
            TrainingSessionsAdded = counters.TrainingSessionsAdded,
            TrainingSessionsSkipped = counters.TrainingSessionsSkipped,
        };
    }

    // ------------------------------------------------------------- JOUEURS

    /// <summary>Rapproche ou crée chaque joueur de la source. Rend la table identifiant source vers
    /// identifiant cible.</summary>
    private static Dictionary<long, long> MergePlayers(
        SqliteConnection source, SqliteConnection target, Dictionary<long, long> known, Counters counters)
    {
        var playerDao = new PlayerDao(target);

        // Deux joueurs peuvent porter le même nom normalisé (« Léa » et « Lea ») : on les apparie
        // dans l'ordre des identifiants, le premier avec le premier, pour que rejouer la fusion
        // retombe sur les mêmes couples au lieu d'en créer un troisième.
        var available = new Dictionary<string, Queue<PlayerEntity>>(StringComparer.Ordinal);
        var here = target.Query("SELECT * FROM players ORDER BY id ASC", EntityMappers.Player).ToDictionary(player => player.Id);
        foreach (var player in here.Values.OrderBy(player => player.Id).ExceptBy(known.Values, player => player.Id))
        {
            Enqueue(available, PlayerNames.Normalize(player.Name), player);
        }

        var playerIds = new Dictionary<long, long>();
        foreach (var player in source.Query("SELECT * FROM players ORDER BY id ASC", EntityMappers.Player))
        {
            PlayerEntity existing;
            if (known.TryGetValue(player.Id, out var knownId)) existing = here[knownId];
            else TryDequeue(available, PlayerNames.Normalize(player.Name), out existing);
            if (existing is not null)
            {
                playerIds[player.Id] = existing.Id;
                counters.PlayersMatched++;

                // La fiche d'ici fait foi, sauf pour l'annonce vocale qu'elle n'a pas : autant ne
                // pas faire retaper une phrase qui existe déjà de l'autre côté.
                if (string.IsNullOrWhiteSpace(existing.TurnAnnouncement) && !string.IsNullOrWhiteSpace(player.TurnAnnouncement))
                {
                    playerDao.UpdatePlayer(existing with { TurnAnnouncement = player.TurnAnnouncement });
                }
            }
            else
            {
                playerIds[player.Id] = playerDao.InsertPlayer(player with { Id = 0 });
                counters.PlayersCreated++;
            }
        }
        return playerIds;
    }

    // ------------------------------------------------------------- PARTIES

    /// <summary>
    /// Ajoute les parties absentes, avec leur composition et leurs lancers.
    /// Rend la table identifiant source vers identifiant cible, parties déjà présentes comprises
    /// (une olympiade importée doit pouvoir s'y rattacher).
    /// </summary>
    private static Dictionary<long, long> MergeMatches(
        SqliteConnection source,
        SqliteConnection target,
        Dictionary<long, long> existing,
        Dictionary<long, long> playerIds,
        Counters counters,
        IProgress<double>? progress)
    {
        var matchDao = new MatchDao(target);

        var sourcePlayers = new Dictionary<long, List<MatchPlayerEntity>>();
        foreach (var matchPlayer in source.Query(
                     "SELECT * FROM match_players ORDER BY matchId ASC, orderPosition ASC", EntityMappers.MatchPlayer))
        {
            // Un joueur que la source ne connaît plus ne peut pas être rattaché : sa ligne est laissée.
            if (!playerIds.TryGetValue(matchPlayer.PlayerId, out var playerId)) continue;
            Add(sourcePlayers, matchPlayer.MatchId, matchPlayer with { PlayerId = playerId });
        }

        var matchIds = new Dictionary<long, long>();
        var added = new Dictionary<long, long>();
        foreach (var match in source.Query("SELECT * FROM matches ORDER BY id ASC", EntityMappers.Match))
        {
            var players = sourcePlayers.GetValueOrDefault(match.Id) ?? [];
            long? winnerId = match.WinnerPlayerId is { } winner && playerIds.TryGetValue(winner, out var mappedWinner)
                ? mappedWinner
                : null;
            if (existing.TryGetValue(match.Id, out var existingId))
            {
                matchIds[match.Id] = existingId;
                counters.MatchesSkipped++;
                if (TryRestorePlayers(source, target, matchDao, match, existingId, players, winnerId, counters)) added[match.Id] = existingId;
                continue;
            }

            var matchId = matchDao.InsertMatch(match with { Id = 0, WinnerPlayerId = winnerId });
            matchDao.InsertMatchPlayers(players.Select(player => player with { MatchId = matchId }).ToList());

            matchIds[match.Id] = matchId;
            added[match.Id] = matchId;
            counters.MatchesAdded++;
        }

        if (added.Count > 0) CopyThrows(source, target, added, playerIds, counters, progress);
        return matchIds;
    }

    /// <summary>
    /// Recopie les lancers des parties ajoutées, dans l'ordre de leurs identifiants : c'est cet ordre
    /// qui fait le déroulé d'une partie, il doit rester le même sous les nouveaux identifiants.
    /// La commande d'insertion est préparée une fois : c'est de loin la table la plus longue.
    /// </summary>
    private static void CopyThrows(
        SqliteConnection source,
        SqliteConnection target,
        Dictionary<long, long> addedMatchIds,
        Dictionary<long, long> playerIds,
        Counters counters,
        IProgress<double>? progress)
    {
        var total = progress is null ? 0 : source.ScalarLong("SELECT COUNT(*) FROM throws");
        long read = 0;

        using var insert = target.CreateCommand();
        insert.CommandText =
            "INSERT INTO `throws` (`matchId`,`playerId`,`legIndex`,`turnIndex`,`dartIndex`,`baseValue`,`multiplier`,`isBust`,`timestamp`) "
            + "VALUES (:matchId,:playerId,:legIndex,:turnIndex,:dartIndex,:baseValue,:multiplier,:isBust,:timestamp)";
        var matchId = insert.Parameters.Add(":matchId", SqliteType.Integer);
        var playerId = insert.Parameters.Add(":playerId", SqliteType.Integer);
        var legIndex = insert.Parameters.Add(":legIndex", SqliteType.Integer);
        var turnIndex = insert.Parameters.Add(":turnIndex", SqliteType.Integer);
        var dartIndex = insert.Parameters.Add(":dartIndex", SqliteType.Integer);
        var baseValue = insert.Parameters.Add(":baseValue", SqliteType.Integer);
        var multiplier = insert.Parameters.Add(":multiplier", SqliteType.Integer);
        var isBust = insert.Parameters.Add(":isBust", SqliteType.Integer);
        var timestamp = insert.Parameters.Add(":timestamp", SqliteType.Integer);

        using var select = source.CreateCommand();
        select.CommandText = "SELECT * FROM throws ORDER BY id ASC";
        using var reader = select.ExecuteReader();
        if (!reader.Read()) return;
        var map = EntityMappers.Throw(reader);
        do
        {
            if (total > 0 && read++ % SqlScript.ProgressStep == 0) progress?.Report((double)read / total);
            var throwEntity = map(reader);
            if (!addedMatchIds.TryGetValue(throwEntity.MatchId, out var newMatchId)) continue;
            if (!playerIds.TryGetValue(throwEntity.PlayerId, out var newPlayerId)) continue;

            matchId.Value = newMatchId;
            playerId.Value = newPlayerId;
            legIndex.Value = throwEntity.LegIndex;
            turnIndex.Value = throwEntity.TurnIndex;
            dartIndex.Value = throwEntity.DartIndex;
            baseValue.Value = throwEntity.BaseValue;
            multiplier.Value = throwEntity.Multiplier;
            isBust.Value = throwEntity.IsBust ? 1 : 0;
            timestamp.Value = throwEntity.Timestamp;
            insert.ExecuteNonQuery();
            counters.ThrowsAdded++;
        }
        while (reader.Read());
    }

    /// <summary>
    /// Rend à une partie d'ici les joueurs qu'elle a perdus avec leur fiche. La composition et les
    /// lancers du fichier remplacent ceux d'ici, pour garder le déroulé dans l'ordre : seulement si le
    /// fichier contient déjà tout ce qu'il y a ici.
    /// </summary>
    private static bool TryRestorePlayers(
        SqliteConnection source, SqliteConnection target, MatchDao matchDao, MatchEntity match, long matchId,
        List<MatchPlayerEntity> players, long? winnerId, Counters counters)
    {
        const string countThrows = "SELECT COUNT(*) FROM throws WHERE matchId = :matchId";
        var here = matchDao.GetMatchPlayers(matchId).Select(player => player.PlayerId).ToHashSet();
        if (players.Count <= here.Count || !here.IsSubsetOf(players.Select(player => player.PlayerId))) return false;
        var throwsHere = target.ScalarLong(countThrows, P(":matchId", matchId));
        if (throwsHere > source.ScalarLong(countThrows, P(":matchId", match.Id))) return false;

        target.Execute("DELETE FROM throws WHERE matchId = :matchId", P(":matchId", matchId));
        target.Execute("DELETE FROM match_players WHERE matchId = :matchId", P(":matchId", matchId));
        matchDao.InsertMatchPlayers(players.Select(player => player with { MatchId = matchId }).ToList());
        target.Execute(
            "UPDATE matches SET status = :status, winnerPlayerId = :winner, endedAt = :endedAt WHERE id = :matchId",
            P(":status", match.Status.StorageName()), P(":winner", winnerId), P(":endedAt", match.EndedAt), P(":matchId", matchId));
        counters.ThrowsAdded -= (int)throwsHere;
        return true;
    }

    // -------------------------------------------------------------- OLYMPIADE

    private static void MergeOlympiads(
        SqliteConnection source,
        SqliteConnection target,
        Dictionary<long, long> playerIds,
        Dictionary<long, long> matchIds,
        Counters counters)
    {
        var olympiadDao = new OlympiadDao(target);

        var existing = new Dictionary<string, Queue<long>>(StringComparer.Ordinal);
        foreach (var olympiad in target.Query("SELECT * FROM olympiads ORDER BY id ASC", EntityMappers.Olympiad))
        {
            Enqueue(existing, OlympiadKey(olympiad), olympiad.Id);
        }

        var sourceOlympiads = source.Query("SELECT * FROM olympiads ORDER BY id ASC", EntityMappers.Olympiad);
        if (sourceOlympiads.Count == 0) return;

        // Les tables d'olympiade sont petites : on les lit en entier, une fois, plutôt qu'une requête
        // par équipe ou par rencontre.
        var teams = source.Query("SELECT * FROM olympiad_teams ORDER BY id ASC", EntityMappers.OlympiadTeam);
        var members = source.Query("SELECT * FROM olympiad_team_members", EntityMappers.OlympiadTeamMember);
        var scores = source.Query("SELECT * FROM olympiad_scores", EntityMappers.OlympiadScore);
        var dartsMatches = source.Query("SELECT * FROM olympiad_darts_matches", EntityMappers.OlympiadDartsMatch);
        var matches = source.Query("SELECT * FROM olympiad_matches ORDER BY id ASC", EntityMappers.OlympiadMatch);
        var sets = source.Query("SELECT * FROM olympiad_match_sets", EntityMappers.OlympiadMatchSet);
        var matchPlayers = source.Query("SELECT * FROM olympiad_match_players", EntityMappers.OlympiadMatchPlayer);

        foreach (var olympiad in sourceOlympiads)
        {
            if (TryDequeue(existing, OlympiadKey(olympiad), out _))
            {
                counters.OlympiadsSkipped++;
                continue;
            }

            var olympiadId = olympiadDao.InsertOlympiad(olympiad with { Id = 0 });
            counters.OlympiadsAdded++;

            var teamIds = new Dictionary<long, long>();
            foreach (var team in teams.Where(team => team.OlympiadId == olympiad.Id))
            {
                teamIds[team.Id] = olympiadDao.InsertTeam(team with { Id = 0, OlympiadId = olympiadId });
            }

            olympiadDao.InsertMembers(
                members
                    .Where(member => teamIds.ContainsKey(member.TeamId) && playerIds.ContainsKey(member.PlayerId))
                    .Select(member => new OlympiadTeamMemberEntity
                    {
                        TeamId = teamIds[member.TeamId],
                        PlayerId = playerIds[member.PlayerId],
                    })
                    .ToList());

            foreach (var score in scores.Where(score => teamIds.ContainsKey(score.TeamId)))
            {
                olympiadDao.UpsertScore(score with { TeamId = teamIds[score.TeamId] });
            }

            foreach (var link in dartsMatches.Where(link => link.OlympiadId == olympiad.Id))
            {
                if (!matchIds.TryGetValue(link.MatchId, out var matchId)) continue;
                olympiadDao.LinkDartsMatch(new OlympiadDartsMatchEntity { OlympiadId = olympiadId, MatchId = matchId });
            }

            foreach (var match in matches.Where(match => match.OlympiadId == olympiad.Id))
            {
                if (!teamIds.TryGetValue(match.TeamAId, out var teamAId)) continue;
                if (!teamIds.TryGetValue(match.TeamBId, out var teamBId)) continue;

                var newMatchId = olympiadDao.InsertMatch(
                    match with { Id = 0, OlympiadId = olympiadId, TeamAId = teamAId, TeamBId = teamBId });
                olympiadDao.InsertSets(
                    sets.Where(set => set.MatchId == match.Id).Select(set => set with { MatchId = newMatchId }).ToList());
                olympiadDao.InsertMatchPlayers(
                    matchPlayers
                        .Where(player => player.MatchId == match.Id && playerIds.ContainsKey(player.PlayerId))
                        .Select(player => player with { MatchId = newMatchId, PlayerId = playerIds[player.PlayerId] })
                        .ToList());
            }
        }
    }

    private static string OlympiadKey(OlympiadEntity olympiad) =>
        $"{olympiad.CreatedAt}|{PlayerNames.Normalize(olympiad.Name)}";

    // -------------------------------------------------------- ENTRAÎNEMENT

    private static void MergeTrainingSessions(
        SqliteConnection source, SqliteConnection target, Dictionary<long, long> playerIds, Counters counters)
    {
        var trainingDao = new TrainingDao(target);

        var existing = new Dictionary<string, Queue<long>>(StringComparer.Ordinal);
        foreach (var session in target.Query("SELECT * FROM training_sessions ORDER BY id ASC", EntityMappers.TrainingSession))
        {
            Enqueue(existing, SessionKey(session, session.PlayerId), session.Id);
        }

        foreach (var session in source.Query("SELECT * FROM training_sessions ORDER BY id ASC", EntityMappers.TrainingSession))
        {
            if (!playerIds.TryGetValue(session.PlayerId, out var playerId)) continue;
            if (TryDequeue(existing, SessionKey(session, playerId), out _))
            {
                counters.TrainingSessionsSkipped++;
                continue;
            }

            trainingDao.InsertSession(session with { Id = 0, PlayerId = playerId });
            counters.TrainingSessionsAdded++;
        }
    }

    private static string SessionKey(TrainingSessionEntity session, long targetPlayerId) =>
        $"{targetPlayerId}|{session.Kind.StorageName()}|{session.StartedAt}";

    // -------------------------------------------------------------- OUTILS

    // Les files servent de multi-ensembles : deux lignes de même clé côté cible absorbent deux
    // lignes de même clé côté source, pas davantage.

    private static void Enqueue<T>(Dictionary<string, Queue<T>> index, string key, T value)
    {
        if (!index.TryGetValue(key, out var queue)) index[key] = queue = new Queue<T>();
        queue.Enqueue(value);
    }

    private static bool TryDequeue<T>(Dictionary<string, Queue<T>> index, string key, out T value)
    {
        if (index.TryGetValue(key, out var queue) && queue.Count > 0)
        {
            value = queue.Dequeue();
            return true;
        }
        value = default!;
        return false;
    }

    private static void Add<T>(Dictionary<long, List<T>> index, long key, T value)
    {
        if (!index.TryGetValue(key, out var list)) index[key] = list = [];
        list.Add(value);
    }

    private sealed class Counters
    {
        public int PlayersCreated;
        public int PlayersMatched;
        public int MatchesAdded;
        public int MatchesSkipped;
        public int ThrowsAdded;
        public int OlympiadsAdded;
        public int OlympiadsSkipped;
        public int TrainingSessionsAdded;
        public int TrainingSessionsSkipped;
    }
}
