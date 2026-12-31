using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data;

/// <summary>
/// Le seul point d'entrée du reste de l'app vers la base.
///
/// Toutes les opérations sont asynchrones : elles s'exécutent hors du thread UI, l'une après l'autre
/// (une seule connexion, un seul verrou). Chaque écriture se fait dans une transaction, puis lève
/// <see cref="Changed"/> avec les tables touchées : c'est ce qui remplace les <c>Flow</c> de Room.
///
/// Classe partielle : les statistiques sont dans <c>DartRepository.Stats.cs</c>.
/// </summary>
public sealed partial class DartRepository : IDataChangeNotifier
{
    private readonly DartDatabase _database;

    /// <summary>Verrou qui sérialise tous les accès à la connexion.</summary>
    private readonly object _gate = new();

    private readonly PlayerDao _playerDao;
    private readonly MatchDao _matchDao;
    private readonly MaintenanceDao _maintenanceDao;
    private readonly OlympiadDao _olympiadDao;
    private readonly TrainingDao _trainingDao;

    public DartRepository(DartDatabase database)
    {
        _database = database;
        _playerDao = new PlayerDao(database.Connection);
        _matchDao = new MatchDao(database.Connection);
        _maintenanceDao = new MaintenanceDao(database.Connection);
        _olympiadDao = new OlympiadDao(database.Connection);
        _trainingDao = new TrainingDao(database.Connection);
    }

    /// <inheritdoc />
    public event EventHandler<DataChangedEventArgs>? Changed;

    /// <summary>La base sous-jacente. À n'utiliser qu'à travers <see cref="ReadAsync{T}"/> et
    /// <see cref="WriteAsync{T}"/>, qui tiennent le verrou.</summary>
    internal DartDatabase Database => _database;

    // ------------------------------------------------------ ACCÈS SÉRIALISÉ

    /// <summary>Exécute une lecture hors du thread appelant, sous le verrou de la base.</summary>
    internal Task<T> ReadAsync<T>(Func<SqliteConnection, T> query) =>
        Task.Run(() =>
        {
            lock (_gate)
            {
                return query(_database.Connection);
            }
        });

    /// <summary>
    /// Exécute une écriture hors du thread appelant, sous le verrou, dans une transaction : tout passe
    /// ou rien ne passe. Une fois validée, lève <see cref="Changed"/> avec <paramref name="tables"/>.
    /// </summary>
    /// <param name="tables">Les tables que l'écriture peut toucher, cascades comprises.</param>
    internal async Task<T> WriteAsync<T>(IReadOnlyCollection<string> tables, Func<SqliteConnection, T> work)
    {
        var result = await Task.Run(() =>
        {
            lock (_gate)
            {
                var connection = _database.Connection;
                using var transaction = connection.BeginTransaction();
                var value = work(connection);
                transaction.Commit();
                ForgetStatistics();
                return value;
            }
        });

        // Pas de ConfigureAwait(false) au-dessus : appelé depuis le thread UI, on y revient ici, et
        // les abonnés (des ViewModels) sont prévenus là où ils peuvent toucher à leurs propriétés.
        NotifyChanged(tables);
        return result;
    }

    /// <inheritdoc cref="WriteAsync{T}(IReadOnlyCollection{string}, Func{SqliteConnection, T})" />
    internal Task WriteAsync(IReadOnlyCollection<string> tables, Action<SqliteConnection> work) =>
        WriteAsync(tables, connection =>
        {
            work(connection);
            return true;
        });

    /// <summary>Prévient les abonnés que <paramref name="tables"/> ont changé.</summary>
    internal void NotifyChanged(IReadOnlyCollection<string> tables)
    {
        if (tables.Count == 0) return;
        ForgetStatistics();
        Changed?.Invoke(this, new DataChangedEventArgs(tables));
    }

    // ------------------------------------------------------------- JOUEURS

    public Task<IReadOnlyList<PlayerEntity>> GetAllPlayersAsync() => ReadAsync(_ => _playerDao.GetAllPlayers());

    public Task<PlayerEntity?> GetPlayerByIdAsync(long playerId) => ReadAsync(_ => _playerDao.GetPlayerById(playerId));

    public Task<long> InsertPlayerAsync(string name, string colorHex, string? turnAnnouncement = null) =>
        WriteAsync(
            [DartTables.Players],
            _ => _playerDao.InsertPlayer(
                new PlayerEntity { Name = name, AvatarColorHex = colorHex, TurnAnnouncement = turnAnnouncement }));

    public Task UpdatePlayerAsync(PlayerEntity player) =>
        WriteAsync([DartTables.Players], _ => _playerDao.UpdatePlayer(player));

    /// <summary>Supprime un joueur et, en cascade, sa présence dans les parties, ses lancers, ses
    /// équipes d'olympiade et ses séances d'entraînement.</summary>
    public Task DeletePlayerAsync(PlayerEntity player) =>
        WriteAsync(DartTables.PlayerCascade, _ => _playerDao.DeletePlayer(player));

    // ------------------------------------------------------------- PARTIES

    /// <param name="teamByPlayerId">Composition des équipes pour les modes équipe. Null ou vide pour
    /// les modes individuels.</param>
    public Task<long> CreateMatchAsync(
        GameType gameType,
        int startingScore,
        bool doubleOut,
        IReadOnlyList<long> playerIds,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null) =>
        WriteAsync(
            [DartTables.Matches, DartTables.MatchPlayers],
            _ =>
            {
                var matchId = _matchDao.InsertMatch(
                    new MatchEntity { GameType = gameType, StartingScore = startingScore, DoubleOut = doubleOut });
                var matchPlayers = playerIds
                    .Select((playerId, index) => new MatchPlayerEntity
                    {
                        MatchId = matchId,
                        PlayerId = playerId,
                        OrderPosition = index + 1,
                        TeamNumber = teamByPlayerId != null && teamByPlayerId.TryGetValue(playerId, out var team) ? team : 0,
                    })
                    .ToList();
                _matchDao.InsertMatchPlayers(matchPlayers);
                return matchId;
            });

    public Task<MatchEntity?> GetMatchByIdAsync(long matchId) => ReadAsync(_ => _matchDao.GetMatchById(matchId));

    public Task<IReadOnlyList<MatchPlayerEntity>> GetMatchPlayersAsync(long matchId) =>
        ReadAsync(_ => _matchDao.GetMatchPlayers(matchId));

    /// <summary>Composition de plusieurs parties en une requête, groupée par partie.</summary>
    public Task<IReadOnlyDictionary<long, IReadOnlyList<MatchPlayerEntity>>> GetMatchPlayersByMatchAsync(
        IReadOnlyList<long> matchIds)
    {
        if (matchIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyDictionary<long, IReadOnlyList<MatchPlayerEntity>>>(
                new Dictionary<long, IReadOnlyList<MatchPlayerEntity>>());
        }

        return ReadAsync<IReadOnlyDictionary<long, IReadOnlyList<MatchPlayerEntity>>>(
            _ => _matchDao.GetMatchPlayersFor(matchIds)
                .GroupBy(matchPlayer => matchPlayer.MatchId)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<MatchPlayerEntity>)group.ToList()));
    }

    public Task<IReadOnlyList<ThrowEntity>> GetMatchThrowsAsync(long matchId) =>
        ReadAsync(_ => _matchDao.GetMatchThrows(matchId));

    public Task SetKillerTargetNumberAsync(long matchId, long playerId, int targetNumber) =>
        WriteAsync([DartTables.MatchPlayers], _ => _matchDao.SetKillerTargetNumber(matchId, playerId, targetNumber));

    public Task<long> RegisterThrowAsync(
        long matchId, long playerId, int turnIndex, int dartIndex, int baseValue, int multiplier, bool isBust) =>
        WriteAsync(
            [DartTables.Throws],
            _ => _matchDao.InsertThrow(
                new ThrowEntity
                {
                    MatchId = matchId,
                    PlayerId = playerId,
                    TurnIndex = turnIndex,
                    DartIndex = dartIndex,
                    BaseValue = baseValue,
                    Multiplier = multiplier,
                    IsBust = isBust,
                }));

    /// <summary>
    /// Annule le dernier lancer. Si ce lancer terminait la partie, celle-ci repasse en cours pour que
    /// le rejeu reparte d'un état cohérent.
    /// </summary>
    public Task UndoLastThrowAsync(long matchId) =>
        WriteAsync(
            [DartTables.Throws, DartTables.Matches, DartTables.MatchPlayers],
            _ =>
            {
                _matchDao.DeleteLastThrow(matchId);
                _matchDao.ReopenMatch(matchId);
                _matchDao.ClearWinners(matchId);
            });

    public Task DeleteMatchAsync(long matchId) =>
        WriteAsync(DartTables.MatchCascade, _ => _matchDao.DeleteMatch(matchId));

    /// <summary>
    /// Clôture la partie et fige tout ce qui ne serait plus recalculable après.
    ///
    /// <paramref name="finalRanks"/> contient tout le monde, pas seulement le vainqueur : c'est ce qui
    /// alimente les podiums du classement général. <paramref name="killerOutcomes"/> fige de la même
    /// façon les éliminations, que seul le rejeu sait attribuer et qui s'arrête au lancer gagnant.
    /// </summary>
    public Task CompleteMatchAsync(
        long matchId,
        long winnerId,
        int finalScore,
        IReadOnlyDictionary<long, int>? finalRanks = null,
        IReadOnlyDictionary<long, KillerOutcome>? killerOutcomes = null) =>
        WriteAsync(
            [DartTables.Matches, DartTables.MatchPlayers],
            _ =>
            {
                _matchDao.CompleteMatch(matchId, winnerId);
                if (finalRanks != null)
                {
                    foreach (var (playerId, rank) in finalRanks) _matchDao.SetFinalRank(matchId, playerId, rank);
                }
                if (killerOutcomes != null)
                {
                    foreach (var (playerId, outcome) in killerOutcomes)
                    {
                        _matchDao.SetKillerOutcome(matchId, playerId, outcome.Eliminations, outcome.WasEliminated);
                    }
                }

                // En duo, l'équipe entière gagne : sans ça le coéquipier qui n'a pas lancé la fléchette
                // gagnante n'aurait aucune victoire à son compteur.
                var winners = finalRanks?.Where(entry => entry.Value == 1).Select(entry => entry.Key).ToList() ?? [];
                if (winners.Count == 0) winners.Add(winnerId);
                foreach (var winner in winners) _matchDao.MarkPlayerAsWinner(matchId, winner, finalScore);
            });

    public Task<IReadOnlyList<MatchEntity>> GetAllMatchesAsync() => ReadAsync(_ => _matchDao.GetAllMatches());

    public Task<IReadOnlyList<MatchEntity>> GetInProgressMatchesAsync() =>
        ReadAsync(_ => _matchDao.GetInProgressMatches());

    // -------------------------------------------------------------- OLYMPIADE

    public Task<IReadOnlyList<OlympiadEntity>> GetOlympiadsAsync() => ReadAsync(_ => _olympiadDao.ObserveOlympiads());

    public Task<OlympiadEntity?> GetOlympiadAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveOlympiad(olympiadId));

    public Task<long> CreateOlympiadAsync(string name, long eventDate) =>
        WriteAsync(
            [DartTables.Olympiads],
            _ => _olympiadDao.InsertOlympiad(new OlympiadEntity { Name = name, EventDate = eventDate }));

    public Task UpdateOlympiadAsync(long olympiadId, string name, long eventDate) =>
        WriteAsync([DartTables.Olympiads], _ => _olympiadDao.UpdateOlympiad(olympiadId, name, eventDate));

    public Task DeleteOlympiadAsync(long olympiadId) =>
        WriteAsync(DartTables.OlympiadCascade, _ => _olympiadDao.DeleteOlympiad(olympiadId));

    public Task<IReadOnlyList<OlympiadTeamEntity>> GetOlympiadTeamsAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveTeams(olympiadId));

    public Task<IReadOnlyList<OlympiadTeamMemberEntity>> GetOlympiadMembersAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveMembers(olympiadId));

    /// <summary>
    /// Crée une équipe et sa composition d'un coup.
    ///
    /// L'ordre d'affichage est celui de création : une équipe ajoutée en cours de route se range à la
    /// fin plutôt que de s'intercaler au hasard des <c>id</c>.
    /// </summary>
    public Task<long> AddOlympiadTeamAsync(long olympiadId, string name, string colorHex, IReadOnlyList<long> playerIds) =>
        WriteAsync(
            [DartTables.OlympiadTeams, DartTables.OlympiadTeamMembers],
            _ =>
            {
                var teamId = _olympiadDao.InsertTeam(
                    new OlympiadTeamEntity
                    {
                        OlympiadId = olympiadId,
                        Name = name,
                        ColorHex = colorHex,
                        OrderPosition = _olympiadDao.LastTeamPosition(olympiadId) + 1,
                    });
                _olympiadDao.InsertMembers(Members(teamId, playerIds));
                return teamId;
            });

    /// <summary>Renomme, recolorie et recompose une équipe : la composition est remplacée en entier.</summary>
    public Task UpdateOlympiadTeamAsync(long teamId, string name, string colorHex, IReadOnlyList<long> playerIds) =>
        WriteAsync(
            [DartTables.OlympiadTeams, DartTables.OlympiadTeamMembers],
            _ =>
            {
                _olympiadDao.UpdateTeam(teamId, name, colorHex);
                _olympiadDao.ClearMembers(teamId);
                _olympiadDao.InsertMembers(Members(teamId, playerIds));
            });

    public Task DeleteOlympiadTeamAsync(long teamId) =>
        WriteAsync(DartTables.OlympiadTeamCascade, _ => _olympiadDao.DeleteTeam(teamId));

    public Task<IReadOnlyList<OlympiadScoreEntity>> GetOlympiadScoresAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveScores(olympiadId));

    /// <summary>Enregistre un score, ou l'efface si <paramref name="value"/> est nul (équipe qui n'a
    /// pas disputé l'épreuve).</summary>
    public Task SetOlympiadScoreAsync(long teamId, OlympiadSport sport, double? value) =>
        WriteAsync(
            [DartTables.OlympiadScores],
            _ =>
            {
                if (value is null)
                {
                    _olympiadDao.DeleteScore(teamId, sport);
                }
                else
                {
                    _olympiadDao.UpsertScore(new OlympiadScoreEntity { TeamId = teamId, Sport = sport, Value = value.Value });
                }
            });

    public Task<IReadOnlyList<OlympiadMatchEntity>> GetOlympiadMatchesAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveMatches(olympiadId));

    public Task<IReadOnlyList<OlympiadMatchSetEntity>> GetOlympiadMatchSetsAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveMatchSets(olympiadId));

    public Task<IReadOnlyList<OlympiadMatchPlayerEntity>> GetOlympiadMatchPlayersAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveMatchPlayers(olympiadId));

    /// <summary>
    /// Enregistre une rencontre : ses manches et qui l'a jouée.
    /// </summary>
    /// <param name="matchId">Rencontre existante à corriger, ou null pour en créer une.</param>
    /// <param name="sets">Scores de chaque manche, dans l'ordre. Une manche à 0-0 n'est pas
    /// enregistrée : elle n'a pas été jouée (la troisième d'un 2-0).</param>
    /// <returns>L'identifiant de la rencontre enregistrée.</returns>
    public Task<long> SaveOlympiadMatchAsync(
        long olympiadId,
        long? matchId,
        OlympiadSport sport,
        long teamAId,
        long teamBId,
        IReadOnlyList<(int ScoreA, int ScoreB)> sets,
        IReadOnlyList<long> teamAPlayerIds,
        IReadOnlyList<long> teamBPlayerIds) =>
        WriteAsync(
            DartTables.OlympiadMatchCascade,
            _ =>
            {
                var id = matchId ?? _olympiadDao.InsertMatch(
                    new OlympiadMatchEntity { OlympiadId = olympiadId, Sport = sport, TeamAId = teamAId, TeamBId = teamBId });

                _olympiadDao.ClearSets(id);
                var playedSets = new List<OlympiadMatchSetEntity>();
                for (var index = 0; index < sets.Count; index++)
                {
                    var (scoreA, scoreB) = sets[index];
                    if (scoreA == 0 && scoreB == 0) continue;
                    playedSets.Add(
                        new OlympiadMatchSetEntity { MatchId = id, SetIndex = index + 1, ScoreA = scoreA, ScoreB = scoreB });
                }
                _olympiadDao.InsertSets(playedSets);

                _olympiadDao.ClearMatchPlayers(id);
                var players = new List<OlympiadMatchPlayerEntity>(teamAPlayerIds.Count + teamBPlayerIds.Count);
                foreach (var playerId in teamAPlayerIds)
                {
                    players.Add(new OlympiadMatchPlayerEntity { MatchId = id, PlayerId = playerId, IsTeamA = true });
                }
                foreach (var playerId in teamBPlayerIds)
                {
                    players.Add(new OlympiadMatchPlayerEntity { MatchId = id, PlayerId = playerId, IsTeamA = false });
                }
                _olympiadDao.InsertMatchPlayers(players);

                return id;
            });

    public Task DeleteOlympiadMatchAsync(long matchId) =>
        WriteAsync(DartTables.OlympiadMatchCascade, _ => _olympiadDao.DeleteMatch(matchId));

    public Task<IReadOnlyList<OlympiadDartsMatchEntity>> GetOlympiadDartsMatchesAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveDartsMatches(olympiadId));

    public Task<IReadOnlyList<DartsPlacementRow>> GetOlympiadDartsPlacementsAsync(long olympiadId) =>
        ReadAsync(_ => _olympiadDao.ObserveDartsPlacements(olympiadId));

    public Task SetOlympiadDartsMatchAsync(long olympiadId, long matchId, bool selected) =>
        WriteAsync(
            [DartTables.OlympiadDartsMatches],
            _ =>
            {
                if (selected)
                {
                    _olympiadDao.LinkDartsMatch(new OlympiadDartsMatchEntity { OlympiadId = olympiadId, MatchId = matchId });
                }
                else
                {
                    _olympiadDao.UnlinkDartsMatch(olympiadId, matchId);
                }
            });

    private static List<OlympiadTeamMemberEntity> Members(long teamId, IReadOnlyList<long> playerIds) =>
        playerIds.Select(playerId => new OlympiadTeamMemberEntity { TeamId = teamId, PlayerId = playerId }).ToList();

    // -------------------------------------------------------------- ENTRETIEN

    public Task<PurgePreview> PreviewPurgeAsync(PurgeFilter filter, bool includePlayers) =>
        ReadAsync(_ => new PurgePreview(
            Matches: _maintenanceDao.CountMatches(
                filter.GameTypeNames, filter.AllGameTypes, filter.From, filter.To, filter.OnlyCompletedFlag),
            Throws: _maintenanceDao.CountThrows(
                filter.GameTypeNames, filter.AllGameTypes, filter.From, filter.To, filter.OnlyCompletedFlag),
            Players: includePlayers ? _maintenanceDao.CountPlayers() : 0));

    /// <summary>Supprime les parties correspondant au filtre (et, en cascade, leurs lancers).</summary>
    public Task<int> PurgeMatchesAsync(PurgeFilter filter) =>
        WriteAsync(
            DartTables.MatchCascade,
            _ => _maintenanceDao.DeleteMatches(
                filter.GameTypeNames, filter.AllGameTypes, filter.From, filter.To, filter.OnlyCompletedFlag));

    /// <summary>Ne supprime que les lancers, en gardant les parties et leur composition.</summary>
    public Task<int> PurgeThrowsAsync(PurgeFilter filter) =>
        WriteAsync(
            [DartTables.Throws],
            _ => _maintenanceDao.DeleteThrows(
                filter.GameTypeNames, filter.AllGameTypes, filter.From, filter.To, filter.OnlyCompletedFlag));

    public Task<int> DeleteAllPlayersAsync() =>
        WriteAsync(DartTables.PlayerCascade, _ => _maintenanceDao.DeleteAllPlayers());

    public Task<int> DeleteOrphanPlayersAsync() =>
        WriteAsync(DartTables.PlayerCascade, _ => _maintenanceDao.DeleteOrphanPlayers());

    // -------------------------------------------------------- ENTRAÎNEMENT

    /// <summary>
    /// Ouvre une séance et rend son identifiant.
    ///
    /// La séance est enregistrée dès le départ, pas à la fin : une séance interrompue (batterie, appel)
    /// laisse ainsi une trace qu'on peut nettoyer, plutôt que de disparaître avec l'écran.
    /// </summary>
    public Task<long> StartTrainingSessionAsync(long playerId, TrainingKind kind) =>
        WriteAsync(
            [DartTables.TrainingSessions],
            _ => _trainingDao.InsertSession(new TrainingSessionEntity { PlayerId = playerId, Kind = kind }));

    /// <summary>Clôt une séance avec son bilan : c'est ce qui la fait compter.</summary>
    public Task FinishTrainingSessionAsync(
        long sessionId, int score, int dartsThrown, int pointsScored, int hits, int attempts) =>
        WriteAsync(
            [DartTables.TrainingSessions],
            _ => _trainingDao.FinishSession(
                sessionId: sessionId,
                endedAt: Timestamps.Now(),
                score: score,
                dartsThrown: dartsThrown,
                pointsScored: pointsScored,
                hits: hits,
                attempts: attempts));

    public Task DeleteTrainingSessionAsync(long sessionId) =>
        WriteAsync([DartTables.TrainingSessions], _ => _trainingDao.DeleteSession(sessionId));

    public Task ClearUnfinishedTrainingSessionsAsync(long playerId) =>
        WriteAsync([DartTables.TrainingSessions], _ => _trainingDao.DeleteUnfinishedSessions(playerId));

    public Task<IReadOnlyList<TrainingSessionEntity>> GetTrainingSessionsAsync(long playerId) =>
        ReadAsync(_ => _trainingDao.ObserveRecentSessions(playerId));

    public Task<TrainingSessionEntity?> GetLatestSkillTestAsync(long playerId) =>
        ReadAsync(_ => _trainingDao.ObserveLatestSkillTest(playerId));

    public Task<double?> GetTrainingBestAverageAsync(long playerId, TrainingKind kind) =>
        ReadAsync(_ => _trainingDao.ObserveBestAverage(playerId, kind));

    public Task<int?> GetTrainingBestScoreAsync(long playerId, TrainingKind kind) =>
        ReadAsync(_ => _trainingDao.ObserveBestScore(playerId, kind));

    public Task<int?> GetTrainingLowestScoreAsync(long playerId, TrainingKind kind) =>
        ReadAsync(_ => _trainingDao.ObserveLowestScore(playerId, kind));

    public Task<int> GetTrainingSessionCountAsync(long playerId) =>
        ReadAsync(_ => _trainingDao.ObserveSessionCount(playerId));
}
