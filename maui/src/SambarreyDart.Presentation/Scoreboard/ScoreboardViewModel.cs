using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Leaderboard;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// La partie en cours.
///
/// Tout est dérivé du journal des lancers : enregistrer ajoute une ligne, annuler retire la dernière,
/// et <see cref="GameReplay"/> recalcule l'état entier. Le journal est gardé en mémoire : un appui
/// change <see cref="State"/> et lève <see cref="Changed"/> avant de rendre la main, l'écriture en
/// base suit dans une file stricte. Si une écriture échoue, celles qui en dépendaient sont
/// abandonnées et la partie est relue telle que la base la connaît.
///
/// À utiliser depuis le thread d'affichage.
/// </summary>
public sealed class ScoreboardViewModel(
    DartRepository repository,
    IGameAudioController? audio = null,
    ICastScoreboard? cast = null,
    ILeaderboardPublisher? publisher = null,
    IDeviceInfoProvider? device = null,
    IDialogService? dialogs = null,
    ScoreboardWriteQueue? writeQueue = null)
{
    private const int DartsPerTurn = 3;
    private const string DefaultAvatarColor = "#FF6200EE";

    private readonly ScoreboardWriteQueue _writes = writeQueue ?? new ScoreboardWriteQueue();

    /// <summary>Les publications se suivent aussi, mais sans jamais retarder une écriture.</summary>
    private readonly ScoreboardWriteQueue _publications = new();

    private SynchronizationContext? _uiContext;
    private long _matchId;
    private bool _isClosed;

    /// <summary>La partie en mémoire ; null tant qu'elle n'est pas lue, ou une fois supprimée.</summary>
    private Game? _game;

    /// <summary>
    /// Numéro de la lecture en base dont découle la mémoire. Une écriture en échec condamne sa
    /// génération : les suivantes supposaient qu'elle avait réussi et attribueraient les fléchettes de travers.
    /// </summary>
    private int _generation = 1;
    private int _brokenGeneration;

    /// <summary>Compte les saisies, pour ne pas les écraser avec une relecture commencée avant elles.</summary>
    private int _edits;
    private bool _isResyncing;
    private volatile bool _completionFailed;

    /// <summary>Levé après chaque changement de <see cref="State"/>.</summary>
    public event Action? Changed;

    public ScoreboardUiState State { get; private set; } = new();

    private bool IsBroken => Volatile.Read(ref _brokenGeneration) >= _generation;

    /// <summary>Lit la partie, une fois finies les écritures en attente, et l'affiche sur la télé.</summary>
    public async Task LoadAsync(long matchId)
    {
        _uiContext = SynchronizationContext.Current;
        _isClosed = false;
        _completionFailed = false;
        if (_matchId != matchId)
        {
            _matchId = matchId;
            _game = null;
            State = new ScoreboardUiState { MatchId = matchId };
        }

        await ReloadAsync(isResync: false);
    }

    /// <summary>
    /// Enregistre une fléchette. L'état est à jour au retour de l'appel ; la tâche rendue est déjà
    /// finie, l'écriture continue en arrière-plan (voir <see cref="WhenSavedAsync"/>).
    /// </summary>
    public Task RegisterThrowAsync(int baseValue, int multiplier)
    {
        if (!CanThrow()) return Task.CompletedTask;

        var isBust = State.GameType.IsX01()
            && State.ActivePlayerRemainingScore is { } remaining
            && GameReplay.EvaluateX01Throw(remaining, baseValue, multiplier, State.DoubleOut).IsBust;

        List<GameSoundEvent> sounds =
            [new GameSoundEvent.ThrowRegistered(State.ActiveTurnName, new DartThrowDisplay(baseValue, multiplier))];
        if (isBust) sounds.Add(new GameSoundEvent.Bust(State.ActiveTurnName));

        AddThrows(1, baseValue, multiplier, isBust, sounds);
        return Task.CompletedTask;
    }

    /// <summary>Solde la volée en cours en ratés, en un appui.</summary>
    public Task RegisterTripleMissAsync()
    {
        if (!CanThrow()) return Task.CompletedTask;

        var misses = DartsPerTurn - State.CurrentTurnDarts.Count;
        if (misses <= 0) return Task.CompletedTask;

        // Volée entière : « trois merdes ». Sur une volée entamée il ne reste que des ratés à solder.
        GameSoundEvent sound = misses == DartsPerTurn
            ? new GameSoundEvent.TripleMiss(State.ActiveTurnName)
            : new GameSoundEvent.ThrowRegistered(State.ActiveTurnName, new DartThrowDisplay(0, 1));

        AddThrows(misses, 0, 1, isBust: false, [sound]);
        return Task.CompletedTask;
    }

    /// <summary>Annule le dernier lancer, y compris celui qui vient de clore la partie.</summary>
    public Task UndoLastThrowAsync()
    {
        if (!CanEdit(out var game)) return Task.CompletedTask;

        List<GameSoundEvent> sounds = [GameSoundEvent.UndoPerformed.Instance];
        if (!game.RemoveLast())
        {
            Play(sounds);
            return Task.CompletedTask;
        }

        var wasCompleted = game.Result.WinnerId is not null;
        var matchId = _matchId;
        _edits++;
        _completionFailed = false;
        Enqueue(async () =>
        {
            await repository.UndoLastThrowAsync(matchId).ConfigureAwait(false);
            // Le classement de cette partie a déjà été publié en la clôturant.
            if (wasCompleted) PublishLeaderboard();
        });

        game.KillerAlert = null;
        // Sans état précédent : revenir en arrière n'annonce ni tour ni élimination.
        Advance(game, previous: null, sounds);
        return Task.CompletedTask;
    }

    public Task AssignKillerTargetNumberAsync(long playerId, int targetNumber)
    {
        if (!CanEdit(out var game) || !game.SetKillerTarget(playerId, targetNumber)) return Task.CompletedTask;

        var matchId = _matchId;
        _edits++;
        Enqueue(() => repository.SetKillerTargetNumberAsync(matchId, playerId, targetNumber));
        Advance(game, game.Result, []);
        return Task.CompletedTask;
    }

    public void DismissKillerAlert()
    {
        if (_game is not { KillerAlert: not null } game) return;
        game.KillerAlert = null;
        State = game.ToState();
        Changed?.Invoke();
    }

    /// <summary>Supprime la partie après ses dernières écritures ; la tâche se termine une fois que c'est fait.</summary>
    public async Task DeleteMatchAsync()
    {
        var (game, matchId) = (_game, _matchId);
        _game = null;
        try
        {
            await _writes.RunAsync(() => repository.DeleteMatchAsync(matchId));
        }
        catch
        {
            _game = game;
            throw;
        }

        cast?.Release();
    }

    /// <summary>
    /// À appeler en quittant la partie : rend son écran d'attente à la télé. Les écritures en attente
    /// se terminent d'elles-mêmes.
    /// </summary>
    public void Close()
    {
        _isClosed = true;
        cast?.Release();
    }

    /// <summary>Se termine quand toutes les saisies faites jusqu'ici sont en base.</summary>
    public Task WhenSavedAsync() => _writes.FlushAsync();

    // ------------------------------------------------------------- SAISIE

    private bool CanThrow() =>
        CanEdit(out var game) && game.Result.WinnerId is null && State.IsLoaded && !State.IsKillerDrawPhase;

    private bool CanEdit([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Game? game)
    {
        game = _game;
        if (game is null) return false;
        if (!IsBroken) return true;

        // La base et la mémoire ne concordent plus : rien de ce qui serait saisi ne s'enregistrerait.
        _ = ResyncAsync(_generation);
        return false;
    }

    private void AddThrows(int count, int baseValue, int multiplier, bool isBust, List<GameSoundEvent> sounds)
    {
        var game = _game!;
        var matchId = _matchId;
        _edits++;
        for (var i = 0; i < count; i++)
        {
            var dart = new LoggedThrow(
                State.ActivePlayerId, State.TurnIndex, State.CurrentTurnDarts.Count + 1 + i, baseValue, multiplier, isBust);
            game.Add(dart);
            // Mise en file avant l'affichage : l'app peut être fermée juste après l'appui.
            Enqueue(() => repository.RegisterThrowAsync(
                matchId, dart.PlayerId, dart.TurnIndex, dart.DartIndex, dart.BaseValue, dart.Multiplier, dart.IsBust));
        }

        Advance(game, game.Result, sounds);
    }

    /// <summary>Rejoue le journal, affiche le résultat, puis fait suivre les sons et la télé.</summary>
    private void Advance(Game game, ReplayResult? previous, List<GameSoundEvent> sounds)
    {
        var result = game.Replay();
        var alert = MatchTransitions.DetectKillerAlert(previous, result, game.Match.GameType, game.Teams);
        if (alert is not null) game.KillerAlert = alert;
        MatchTransitions.AddSounds(sounds, previous, result, alert, game.Teams, game.PlayersById);

        if (result.WinnerId is not null && previous?.WinnerId is null) EnqueueCompletion(game);

        var state = game.ToState();
        State = state;
        Changed?.Invoke();

        Play(sounds);
        cast?.Send(state, MatchTransitions.DetectCastEvent(previous, result, alert, state));
    }

    private void Play(List<GameSoundEvent> sounds)
    {
        if (audio is null) return;
        foreach (var sound in sounds) audio.Handle(sound);
    }

    // -------------------------------------------------- CLÔTURE ET CLASSEMENT

    /// <summary>
    /// Fige tout de suite le classement et les éliminations : ils ne vivent que dans le rejeu, et la
    /// partie en mémoire peut encore changer (annulation) avant que l'écriture parte.
    /// </summary>
    private void EnqueueCompletion(Game game)
    {
        var (matchId, result) = (_matchId, game.Result);
        var winnerId = result.WinnerId!.Value;
        var finalScore = result.X01Players.FirstOrDefault(p => p.PlayerId == winnerId)?.RemainingScore ?? 0;
        var ranks = FinalRanking.Compute(game.Match.GameType, result, game.Teams, game.IsCutThroat);

        Dictionary<long, KillerOutcome>? outcomes = null;
        if (game.Match.GameType.IsKiller())
        {
            outcomes = result.KillerPlayers.ToDictionary(
                player => player.PlayerId,
                player => new KillerOutcome(
                    result.EliminationsByPlayer.GetValueOrDefault(player.PlayerId),
                    result.EliminationOrder.Contains(player.PlayerId)));
        }

        Enqueue(async () =>
        {
            try
            {
                await repository.CompleteMatchAsync(matchId, winnerId, finalScore, ranks, outcomes).ConfigureAwait(false);
            }
            catch
            {
                _completionFailed = true;
                throw;
            }

            PublishLeaderboard();
        });
    }

    /// <summary>
    /// Publie le classement en ligne, sans attendre ni rien signaler. Jamais forcé : un classement en
    /// ligne plus riche n'est pas écrasé. Seule la tablette tient la base qui fait foi.
    /// </summary>
    private void PublishLeaderboard()
    {
        if (publisher is null || (device is not null && !DeviceProfiles.Of(device).IsTablet())) return;

        _ = _publications.RunAsync(async () =>
        {
            try
            {
                var stats = await repository.GetLeaderboardAsync().ConfigureAwait(false);
                var hits = await repository.GetNumberHitsAsync().ConfigureAwait(false);
                await publisher.PublishAsync(LeaderboardPayload.Players(stats, hits)).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Le classement en ligne attendra la prochaine partie : jouer ne dépend pas de lui.
            }
        });
    }

    // ------------------------------------------------------ BASE ET REPRISE

    private void Enqueue(Func<Task> write)
    {
        var generation = _generation;
        _ = _writes.RunAsync(async () =>
        {
            if (Volatile.Read(ref _brokenGeneration) >= generation) return;
            try
            {
                await write().ConfigureAwait(false);
            }
            catch (Exception)
            {
                Volatile.Write(ref _brokenGeneration, generation);
                if (_uiContext is { } context) context.Post(_ => _ = ResyncAsync(generation), null);
                else _ = ResyncAsync(generation);
            }
        });
    }

    private async Task ResyncAsync(int generation)
    {
        if (generation != _generation || _isResyncing) return;
        _isResyncing = true;
        try
        {
            if (!_isClosed) await ReloadAsync(isResync: true);
            dialogs?.Toast("La dernière saisie n'a pas pu être enregistrée. Vérifiez le score.");
        }
        catch (Exception)
        {
            dialogs?.Toast("Enregistrement impossible. Fermez puis rouvrez l'application.");
        }
        finally
        {
            _isResyncing = false;
        }
    }

    private async Task ReloadAsync(bool isResync)
    {
        var matchId = _matchId;
        Game? game;
        int edits;
        do
        {
            edits = _edits;
            game = await _writes.RunAsync(() => ReadGameAsync(matchId));
            if (_isClosed || _matchId != matchId) return;
        }
        while (edits != _edits && !IsBroken);

        _generation++;
        _game = game;
        if (game is null) return;

        var result = game.Result;
        // Partie gagnée mais jamais close : l'app a été fermée entre la dernière fléchette et la clôture.
        var mustComplete = result.WinnerId is not null && game.Match.Status != MatchStatus.Completed && !_completionFailed;
        if (mustComplete) EnqueueCompletion(game);

        var state = game.ToState();
        State = state;
        Changed?.Invoke();

        var isVictory = mustComplete && !isResync;
        if (isVictory)
        {
            List<GameSoundEvent> sounds = [];
            MatchTransitions.AddSounds(sounds, previous: null, result, alert: null, game.Teams, game.PlayersById);
            Play(sounds);
        }

        cast?.Send(state, isVictory ? MatchTransitions.DetectCastEvent(null, result, null, state) : null);
    }

    private async Task<Game?> ReadGameAsync(long matchId)
    {
        var match = await repository.GetMatchByIdAsync(matchId).ConfigureAwait(false);
        if (match is null) return null;

        var matchPlayers = await repository.GetMatchPlayersAsync(matchId).ConfigureAwait(false);
        if (matchPlayers.Count == 0) return null;

        var players = await repository.GetAllPlayersAsync().ConfigureAwait(false);
        var throws = await repository.GetMatchThrowsAsync(matchId).ConfigureAwait(false);
        return new Game(match, matchPlayers, players, throws);
    }

    /// <summary>La partie en mémoire : ce que dit la base, plus les saisies pas encore écrites.</summary>
    private sealed class Game
    {
        private readonly List<ReplayPlayer> _players;
        private readonly List<LoggedThrow> _log;
        private readonly List<ReplayThrow> _throws;
        private readonly ReplayConfig _config;
        private IReadOnlyList<string> _checkoutOptions = [];
        private X01TurnStats _turnStats = X01TurnStats.Empty;

        public Game(
            MatchEntity match,
            IReadOnlyList<MatchPlayerEntity> matchPlayers,
            IReadOnlyList<PlayerEntity> players,
            IReadOnlyList<ThrowEntity> throws)
        {
            Match = match;
            _config = new ReplayConfig(match.GameType, match.StartingScore, match.DoubleOut);
            PlayersById = players.ToDictionary(player => player.Id);
            _players = matchPlayers.Select(p =>
            {
                var player = PlayersById.GetValueOrDefault(p.PlayerId);
                return new ReplayPlayer(
                    p.PlayerId,
                    player?.Name ?? $"Joueur {p.OrderPosition}",
                    player?.AvatarColorHex ?? DefaultAvatarColor,
                    p.KillerTargetNumber);
            }).ToList();
            Teams = matchPlayers.Where(p => p.TeamNumber > 0).ToDictionary(p => p.PlayerId, p => p.TeamNumber);

            // En duo les adversaires sont les équipes, pas les joueurs pris un à un.
            var opponents = match.GameType.IsTeamMode() && Teams.Count > 0
                ? Teams.Values.Distinct().Count()
                : matchPlayers.Count;
            IsCutThroat = opponents > 2;

            _log = new List<LoggedThrow>(throws.Count + 32);
            _throws = new List<ReplayThrow>(throws.Count + 32);
            foreach (var t in throws)
            {
                Add(new LoggedThrow(t.PlayerId, t.TurnIndex, t.DartIndex, t.BaseValue, t.Multiplier, t.IsBust));
            }

            Result = Replay();
        }

        public MatchEntity Match { get; }
        public Dictionary<long, PlayerEntity> PlayersById { get; }
        public Dictionary<long, int> Teams { get; }
        public bool IsCutThroat { get; }
        public ReplayResult Result { get; private set; }
        public KillerAlert? KillerAlert { get; set; }

        public void Add(LoggedThrow dart)
        {
            _log.Add(dart);
            _throws.Add(new ReplayThrow(dart.PlayerId, dart.BaseValue, dart.Multiplier));
        }

        public bool RemoveLast()
        {
            if (_log.Count == 0) return false;
            _log.RemoveAt(_log.Count - 1);
            _throws.RemoveAt(_throws.Count - 1);
            return true;
        }

        public bool SetKillerTarget(long playerId, int targetNumber)
        {
            var index = _players.FindIndex(player => player.PlayerId == playerId);
            if (index < 0) return false;
            _players[index] = _players[index] with { KillerTargetNumber = targetNumber };
            return true;
        }

        public ReplayResult Replay()
        {
            Result = GameReplay.Replay(_config, _players, _throws, IsCutThroat, Teams);
            if (!Match.GameType.IsX01()) return Result;

            _turnStats = X01TurnStats.Of(_log, isOver: Result.WinnerId is not null);
            var active = Result.X01Players.FirstOrDefault(p => p.PlayerId == Result.ActivePlayerId);
            _checkoutOptions = active is null
                ? []
                : CheckoutHelper.GetCheckoutOptions(
                    active.RemainingScore,
                    Math.Clamp(DartsPerTurn - Result.CurrentTurnDarts.Count, 1, DartsPerTurn),
                    Match.DoubleOut);
            return Result;
        }

        public ScoreboardUiState ToState() => new()
        {
            MatchId = Match.Id,
            GameType = Match.GameType,
            StartingScore = Match.StartingScore,
            DoubleOut = Match.DoubleOut,
            IsCutThroat = IsCutThroat,
            X01Players = Result.X01Players,
            CricketPlayers = Result.CricketPlayers,
            KillerPlayers = Result.KillerPlayers,
            ActivePlayerId = Result.ActivePlayerId,
            CurrentTurnDarts = Result.CurrentTurnDarts,
            CheckoutOptions = _checkoutOptions,
            BustMessage = Result.BustMessage,
            Winner = Result.WinnerId is { } id ? PlayersById.GetValueOrDefault(id) : null,
            WinningTeamNumber = Result.WinningTeamNumber,
            TurnIndex = Result.TurnIndex,
            KillerAlert = KillerAlert,
            TeamByPlayerId = Teams,
            LastTurnByPlayerId = _turnStats.LastTurns,
            AverageByPlayerId = _turnStats.Averages,
        };
    }
}
