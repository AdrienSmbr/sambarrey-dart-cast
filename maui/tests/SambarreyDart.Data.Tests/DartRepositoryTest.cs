using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>Les opérations principales du dépôt, contre une vraie base.</summary>
public class DartRepositoryTest : DatabaseTest
{
    // ------------------------------------------------------------- JOUEURS

    [Fact]
    public async Task Les_joueurs_sont_listes_par_nom()
    {
        await Repository.InsertPlayerAsync("Laura", "#FF2196F3");
        var adrien = await Repository.InsertPlayerAsync("Adrien", "#FFFF6D00", turnAnnouncement: "Au tour du champion");

        var players = await Repository.GetAllPlayersAsync();

        Assert.Equal(["Adrien", "Laura"], players.Select(player => player.Name));
        Assert.Equal(adrien, players[0].Id);
        Assert.Equal("#FFFF6D00", players[0].AvatarColorHex);
        Assert.Equal("Au tour du champion", players[0].TurnAnnouncement);
        Assert.Null(players[1].TurnAnnouncement);
        Assert.True(players[0].CreatedAt > 0);
    }

    [Fact]
    public async Task Modifier_un_joueur_change_sa_fiche_sans_toucher_aux_autres()
    {
        var adrien = await Repository.InsertPlayerAsync("Adrien", "#FFFF6D00");
        await Repository.InsertPlayerAsync("Laura", "#FF2196F3");
        var player = (await Repository.GetPlayerByIdAsync(adrien))!;

        await Repository.UpdatePlayerAsync(player with { Name = "Adri", AvatarColorHex = "#FF000000", TurnAnnouncement = "À toi" });

        var updated = await Repository.GetPlayerByIdAsync(adrien);
        Assert.Equal(player with { Name = "Adri", AvatarColorHex = "#FF000000", TurnAnnouncement = "À toi" }, updated);
        Assert.Equal(["Adri", "Laura"], (await Repository.GetAllPlayersAsync()).Select(p => p.Name));
    }

    [Fact]
    public async Task Supprimer_un_joueur_emporte_ses_lancers_et_sa_place_dans_les_parties()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien, laura]);
        await PlayTurn(matchId, adrien, 1, [(20, 3), (20, 3), (20, 3)]);
        await PlayTurn(matchId, laura, 2, [(1, 1)]);
        await Repository.StartTrainingSessionAsync(adrien, TrainingKind.Bobs27);

        await Repository.DeletePlayerAsync((await Repository.GetPlayerByIdAsync(adrien))!);

        Assert.Null(await Repository.GetPlayerByIdAsync(adrien));
        Assert.Equal([laura], (await Repository.GetMatchPlayersAsync(matchId)).Select(player => player.PlayerId));
        Assert.Equal([laura], (await Repository.GetMatchThrowsAsync(matchId)).Select(t => t.PlayerId));
        Assert.Equal(0, Count(Db, DartTables.TrainingSessions));
    }

    // ------------------------------------------------------------- PARTIES

    [Fact]
    public async Task Creer_une_partie_enregistre_ses_reglages_et_ses_joueurs_dans_l_ordre()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var zoe = await AddPlayer("Zoé");
        var before = Timestamps.Now();

        var matchId = await Repository.CreateMatchAsync(GameType.X01_301, 301, doubleOut: false, [zoe, adrien, laura]);

        var match = await Repository.GetMatchByIdAsync(matchId);
        Assert.NotNull(match);
        Assert.Equal(GameType.X01_301, match.GameType);
        Assert.Equal(301, match.StartingScore);
        Assert.False(match.DoubleOut);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Null(match.WinnerPlayerId);
        Assert.Null(match.EndedAt);
        Assert.InRange(match.CreatedAt, before, Timestamps.Now());

        var players = await Repository.GetMatchPlayersAsync(matchId);
        Assert.Equal([zoe, adrien, laura], players.Select(player => player.PlayerId));
        Assert.Equal([1, 2, 3], players.Select(player => player.OrderPosition));
        Assert.All(players, player =>
        {
            Assert.Equal(0, player.TeamNumber);
            Assert.False(player.IsWinner);
            Assert.Equal(0, player.FinalRank);
        });
    }

    [Fact]
    public async Task Une_partie_en_equipes_retient_l_equipe_de_chacun()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var zoe = await AddPlayer("Zoé");

        var matchId = await Repository.CreateMatchAsync(
            GameType.CricketTeam, 0, true, [adrien, laura, zoe],
            teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 });

        // Zoé n'est dans aucune équipe déclarée : 0, comme en individuel.
        Assert.Equal([1, 2, 0], (await Repository.GetMatchPlayersAsync(matchId)).Select(player => player.TeamNumber));
    }

    [Fact]
    public async Task Une_partie_inconnue_n_existe_pas()
    {
        Assert.Null(await Repository.GetMatchByIdAsync(42));
        Assert.Empty(await Repository.GetMatchPlayersAsync(42));
        Assert.Empty(await Repository.GetMatchThrowsAsync(42));
    }

    [Fact]
    public async Task Les_lancers_reviennent_dans_l_ordre_ou_ils_ont_ete_joues()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien, laura]);

        await PlayTurn(matchId, adrien, turnIndex: 1, darts: [(20, 3), (19, 1), (5, 2)]);
        await PlayTurn(matchId, laura, turnIndex: 2, darts: [(20, 1), (20, 1), (25, 2)], isBust: true);

        var throws = await Repository.GetMatchThrowsAsync(matchId);
        Assert.Equal(6, throws.Count);
        Assert.Equal(throws.Select(t => t.Id).Order(), throws.Select(t => t.Id));
        Assert.Equal([(20, 3), (19, 1), (5, 2), (20, 1), (20, 1), (25, 2)], throws.Select(t => (t.BaseValue, t.Multiplier)));
        Assert.Equal([1, 2, 3, 1, 2, 3], throws.Select(t => t.DartIndex));
        Assert.Equal([1, 1, 1, 2, 2, 2], throws.Select(t => t.TurnIndex));
        Assert.All(throws, t => Assert.Equal(1, t.LegIndex));
        // Seule la fléchette qui fait dépasser porte le drapeau.
        Assert.Equal([false, false, false, false, false, true], throws.Select(t => t.IsBust));
    }

    [Fact]
    public async Task Annuler_retire_le_dernier_lancer_et_lui_seul()
    {
        var adrien = await AddPlayer("Adrien");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]);
        var other = await Repository.CreateMatchAsync(GameType.Cricket, 0, true, [adrien]);
        await PlayTurn(matchId, adrien, 1, [(20, 3), (19, 3)]);
        await PlayTurn(other, adrien, 1, [(15, 1)]);

        await Repository.UndoLastThrowAsync(matchId);

        Assert.Equal([(20, 3)], (await Repository.GetMatchThrowsAsync(matchId)).Select(t => (t.BaseValue, t.Multiplier)));
        // Le dernier lancer de la base appartient à l'autre partie : il n'est pas touché.
        Assert.Single(await Repository.GetMatchThrowsAsync(other));
    }

    [Fact]
    public async Task Annuler_sans_lancer_ne_casse_rien()
    {
        var adrien = await AddPlayer("Adrien");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]);

        await Repository.UndoLastThrowAsync(matchId);

        Assert.Empty(await Repository.GetMatchThrowsAsync(matchId));
        Assert.Equal(MatchStatus.InProgress, (await Repository.GetMatchByIdAsync(matchId))?.Status);
    }

    [Fact]
    public async Task Cloturer_fige_le_vainqueur_les_places_et_la_date_de_fin()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var zoe = await AddPlayer("Zoé");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien, laura, zoe]);
        var before = Timestamps.Now();

        await Repository.CompleteMatchAsync(
            matchId, winnerId: laura, finalScore: 0,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [zoe] = 2, [adrien] = 3 });

        var match = (await Repository.GetMatchByIdAsync(matchId))!;
        Assert.Equal(MatchStatus.Completed, match.Status);
        Assert.Equal(laura, match.WinnerPlayerId);
        Assert.NotNull(match.EndedAt);
        Assert.InRange(match.EndedAt.Value, before, Timestamps.Now());

        var players = await Repository.GetMatchPlayersAsync(matchId);
        Assert.Equal([3, 1, 2], players.Select(player => player.FinalRank));
        Assert.Equal([false, true, false], players.Select(player => player.IsWinner));
        Assert.Empty(await Repository.GetInProgressMatchesAsync());
    }

    [Fact]
    public async Task En_duo_toute_l_equipe_gagnante_est_creditee()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var zoe = await AddPlayer("Zoé");
        var tom = await AddPlayer("Tom");
        var matchId = await Repository.CreateMatchAsync(
            GameType.X01Team, 501, true, [adrien, zoe, laura, tom],
            new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [zoe] = 2, [tom] = 2 });

        // Sans ça le coéquipier qui n'a pas lancé la fléchette gagnante n'aurait aucune victoire.
        await Repository.CompleteMatchAsync(
            matchId, winnerId: adrien, finalScore: 7,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [zoe] = 2, [tom] = 2 });

        var players = (await Repository.GetMatchPlayersAsync(matchId)).ToDictionary(player => player.PlayerId);
        Assert.True(players[adrien].IsWinner);
        Assert.True(players[laura].IsWinner);
        Assert.False(players[zoe].IsWinner);
        Assert.False(players[tom].IsWinner);
        Assert.Equal(7, players[adrien].FinalScore);
        Assert.Equal(7, players[laura].FinalScore);
        Assert.Equal(0, players[zoe].FinalScore);
    }

    [Fact]
    public async Task Sans_places_finales_seul_le_vainqueur_designe_est_credite()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var matchId = await Repository.CreateMatchAsync(GameType.Killer, 0, true, [adrien, laura]);

        await Repository.CompleteMatchAsync(matchId, winnerId: laura, finalScore: 3);

        var players = await Repository.GetMatchPlayersAsync(matchId);
        Assert.Equal([false, true], players.Select(player => player.IsWinner));
        Assert.Equal([0, 3], players.Select(player => player.FinalScore));
        Assert.Equal([0, 0], players.Select(player => player.FinalRank));
    }

    [Fact]
    public async Task Le_chiffre_du_Killer_et_son_bilan_sont_enregistres_par_joueur()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var matchId = await Repository.CreateMatchAsync(GameType.KillerCompetitive, 0, true, [adrien, laura]);

        await Repository.SetKillerTargetNumberAsync(matchId, adrien, 17);
        await Repository.SetKillerTargetNumberAsync(matchId, laura, 4);
        await Repository.CompleteMatchAsync(
            matchId, adrien, 0,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 },
            killerOutcomes: new Dictionary<long, KillerOutcome>
            {
                [adrien] = new(Eliminations: 1, WasEliminated: false),
                [laura] = new(Eliminations: 0, WasEliminated: true),
            });

        var players = await Repository.GetMatchPlayersAsync(matchId);
        Assert.Equal([17, 4], players.Select(player => player.KillerTargetNumber));
        Assert.Equal([1, 0], players.Select(player => player.KillerEliminations));
        Assert.Equal([false, true], players.Select(player => player.WasEliminated));
    }

    /// <summary>
    /// Annuler le lancer gagnant : la partie repasse en cours, et tout ce qui n'a de sens que sur une
    /// partie close est effacé. Laisser les éliminations figées ferait doubler le compteur du joueur
    /// à la clôture suivante.
    /// </summary>
    [Fact]
    public async Task Annuler_le_lancer_gagnant_rouvre_la_partie()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var matchId = await Repository.CreateMatchAsync(GameType.KillerCompetitive, 0, true, [adrien, laura]);
        await Repository.SetKillerTargetNumberAsync(matchId, adrien, 17);
        await PlayTurn(matchId, adrien, 1, [(4, 3), (4, 2)]);
        await Repository.CompleteMatchAsync(
            matchId, adrien, 5,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 },
            killerOutcomes: new Dictionary<long, KillerOutcome>
            {
                [adrien] = new(1, false),
                [laura] = new(0, true),
            });

        await Repository.UndoLastThrowAsync(matchId);

        var match = (await Repository.GetMatchByIdAsync(matchId))!;
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Null(match.WinnerPlayerId);
        Assert.Null(match.EndedAt);
        Assert.Single(await Repository.GetMatchThrowsAsync(matchId));
        var players = await Repository.GetMatchPlayersAsync(matchId);
        Assert.All(players, player =>
        {
            Assert.False(player.IsWinner);
            Assert.Equal(0, player.FinalScore);
            Assert.Equal(0, player.FinalRank);
            Assert.Equal(0, player.KillerEliminations);
            Assert.False(player.WasEliminated);
        });
        // Le chiffre tiré, lui, fait partie de la partie en cours : il reste.
        Assert.Equal(17, players[0].KillerTargetNumber);
        Assert.Equal([matchId], (await Repository.GetInProgressMatchesAsync()).Select(m => m.Id));
    }

    [Fact]
    public async Task Supprimer_une_partie_emporte_ses_joueurs_ses_lancers_et_ses_liens_d_olympiade()
    {
        var adrien = await AddPlayer("Adrien");
        var kept = await Repository.CreateMatchAsync(GameType.Cricket, 0, true, [adrien]);
        var deleted = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]);
        await PlayTurn(kept, adrien, 1, [(20, 1)]);
        await PlayTurn(deleted, adrien, 1, [(20, 3), (20, 3)]);
        var olympiadId = await Repository.CreateOlympiadAsync("Test", 1);
        await Repository.SetOlympiadDartsMatchAsync(olympiadId, deleted, selected: true);

        await Repository.DeleteMatchAsync(deleted);

        Assert.Null(await Repository.GetMatchByIdAsync(deleted));
        Assert.Equal([kept], (await Repository.GetAllMatchesAsync()).Select(match => match.Id));
        Assert.Equal(1, Count(Db, DartTables.MatchPlayers));
        Assert.Equal(1, Count(Db, DartTables.Throws));
        Assert.Equal(0, Count(Db, DartTables.OlympiadDartsMatches));
        // Le joueur, lui, reste.
        Assert.Single(await Repository.GetAllPlayersAsync());
    }

    [Fact]
    public async Task Les_parties_sont_listees_de_la_plus_recente_a_la_plus_ancienne()
    {
        var dao = new MatchDao(Db);
        var old = dao.InsertMatch(new MatchEntity { GameType = GameType.Cricket, CreatedAt = 1_000 });
        var recent = dao.InsertMatch(new MatchEntity { GameType = GameType.Killer, CreatedAt = 3_000, Status = MatchStatus.Completed });
        var middle = dao.InsertMatch(new MatchEntity { GameType = GameType.X01_301, CreatedAt = 2_000, Status = MatchStatus.Abandoned });

        Assert.Equal([recent, middle, old], (await Repository.GetAllMatchesAsync()).Select(match => match.Id));
        Assert.Equal([old], (await Repository.GetInProgressMatchesAsync()).Select(match => match.Id));
        Assert.Equal(MatchStatus.Abandoned, (await Repository.GetMatchByIdAsync(middle))?.Status);
    }

    [Fact]
    public async Task La_composition_de_plusieurs_parties_se_lit_en_une_fois()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var first = await Repository.CreateMatchAsync(GameType.Cricket, 0, true, [laura, adrien]);
        var second = await Repository.CreateMatchAsync(GameType.Cricket, 0, true, [adrien]);
        await Repository.CreateMatchAsync(GameType.Cricket, 0, true, [laura]);

        var byMatch = await Repository.GetMatchPlayersByMatchAsync([first, second, 999]);

        Assert.Equal(new[] { first, second }.Order(), byMatch.Keys.Order());
        Assert.Equal([laura, adrien], byMatch[first].Select(player => player.PlayerId));
        Assert.Equal([adrien], byMatch[second].Select(player => player.PlayerId));
        Assert.Empty(await Repository.GetMatchPlayersByMatchAsync([]));
    }

    // ---------------------------------------------- NOTIFICATIONS ET VERROU

    [Fact]
    public async Task Chaque_ecriture_previent_les_abonnes_avec_les_tables_touchees()
    {
        var changes = new List<DataChangedEventArgs>();
        Repository.Changed += (sender, args) =>
        {
            Assert.Same(Repository, sender);
            changes.Add(args);
        };

        var adrien = await Repository.InsertPlayerAsync("Adrien", "#FFFF6D00");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]);
        await Repository.RegisterThrowAsync(matchId, adrien, 1, 1, 20, 3, false);
        await Repository.DeleteMatchAsync(matchId);

        Assert.Equal(4, changes.Count);
        Assert.Equal([DartTables.Players], changes[0].Tables);
        Assert.Equal(new[] { DartTables.Matches, DartTables.MatchPlayers }.Order(), changes[1].Tables.Order());
        Assert.Equal([DartTables.Throws], changes[2].Tables);
        // Une suppression annonce aussi ce qu'elle emporte en cascade.
        Assert.True(changes[3].Touches(DartTables.Throws));
        Assert.True(changes[3].Touches(DartTables.Players, DartTables.Matches));
        Assert.False(changes[3].Touches(DartTables.Players, DartTables.Olympiads));
    }

    /// <summary>Le classement relit tous les lancers : la fléchette saisie pendant ce temps ne doit pas
    /// faire attendre le thread UI, où les abonnés sont prévenus.</summary>
    [Fact]
    public async Task Les_abonnes_sont_prevenus_sans_attendre_une_lecture_longue()
    {
        using var readStarted = new ManualResetEventSlim();
        using var readMayEnd = new ManualResetEventSlim();
        var context = new QueueingContext();
        var notified = false;
        Repository.Changed += (_, _) => notified = true;

        var write = context.Run(() => Repository.InsertPlayerAsync("Zoé", "#FFFF6D00"));
        var continuation = await context.NextAsync();
        var read = Repository.ReadAsync(_ =>
        {
            readStarted.Set();
            return readMayEnd.Wait(TimeSpan.FromSeconds(30));
        });
        Assert.True(readStarted.Wait(TimeSpan.FromSeconds(30)));

        var uiThread = Task.Run(continuation);
        var wasQuick = await Task.WhenAny(uiThread, Task.Delay(TimeSpan.FromSeconds(5))) == uiThread;
        readMayEnd.Set();
        await Task.WhenAll(read, write, uiThread);

        Assert.True(wasQuick);
        Assert.True(notified);
    }

    /// <summary>Un thread UI qu'on fait avancer à la main.</summary>
    private sealed class QueueingContext : SynchronizationContext
    {
        private readonly System.Threading.Channels.Channel<Action> _posted =
            System.Threading.Channels.Channel.CreateUnbounded<Action>();

        public override void Post(SendOrPostCallback callback, object? state) =>
            _posted.Writer.TryWrite(() => callback(state));

        public ValueTask<Action> NextAsync() => _posted.Reader.ReadAsync();

        public T Run<T>(Func<T> action)
        {
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                return action();
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }

    [Fact]
    public async Task Une_lecture_ne_previent_personne()
    {
        var changes = 0;
        Repository.Changed += (_, _) => changes++;

        await Repository.GetAllPlayersAsync();
        await Repository.GetAllMatchesAsync();
        await Repository.GetMatchPlayersByMatchAsync([1]);

        Assert.Equal(0, changes);
    }

    /// <summary>Une écriture en plusieurs temps passe en entier ou pas du tout.</summary>
    [Fact]
    public async Task Une_ecriture_qui_echoue_est_annulee_en_entier_et_ne_previent_personne()
    {
        var adrien = await AddPlayer("Adrien");
        var changes = 0;
        Repository.Changed += (_, _) => changes++;

        // Le second joueur n'existe pas : la clé étrangère refuse sa ligne, après que la partie et
        // le premier joueur ont été insérés.
        await Assert.ThrowsAsync<SqliteException>(
            () => Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien, 999]));

        Assert.Empty(await Repository.GetAllMatchesAsync());
        Assert.Equal(0, Count(Db, DartTables.MatchPlayers));
        Assert.Equal(0, changes);
        // Le dépôt reste utilisable après l'échec.
        Assert.True(await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]) > 0);
    }

    [Fact]
    public async Task Les_ecritures_simultanees_passent_toutes_l_une_apres_l_autre()
    {
        var adrien = await AddPlayer("Adrien");
        var matchId = await Repository.CreateMatchAsync(GameType.X01_501, 501, true, [adrien]);

        var writes = Enumerable.Range(1, 60)
            .Select(index => Task.Run(() => Repository.RegisterThrowAsync(matchId, adrien, index, 1, 20, 1, false)));
        var reads = Enumerable.Range(1, 60).Select(_ => Task.Run(() => Repository.GetMatchThrowsAsync(matchId)));
        var ids = await Task.WhenAll(writes);
        await Task.WhenAll(reads);

        Assert.Equal(60, ids.Distinct().Count());
        Assert.Equal(60, (await Repository.GetMatchThrowsAsync(matchId)).Count);
    }

    /// <summary>
    /// Un ViewModel appelle le dépôt depuis le thread UI : c'est là, et pas sur un thread de travail,
    /// que ses abonnés doivent être prévenus.
    /// </summary>
    [Fact]
    public async Task Les_abonnes_sont_prevenus_dans_le_contexte_de_l_appelant()
    {
        var context = new RecordingContext();
        SynchronizationContext? seenByHandler = null;
        Repository.Changed += (_, _) => seenByHandler = SynchronizationContext.Current;

        var write = await Task.Run(() =>
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                return Repository.InsertPlayerAsync("Adrien", "#FFFF6D00");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        });

        Assert.True(write > 0);
        Assert.Same(context, seenByHandler);
        Assert.True(context.Posts > 0);
    }

    /// <summary>Un contexte de synchronisation qui exécute ce qu'on lui poste en se déclarant courant,
    /// comme le fait celui d'un thread UI.</summary>
    private sealed class RecordingContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback callback, object? state)
        {
            Interlocked.Increment(ref _posts);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var previous = Current;
                SetSynchronizationContext(this);
                try
                {
                    callback(state);
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            });
        }
    }

    // -------------------------------------------------------------- ENTRETIEN

    private async Task<(long Adrien, long Laura, long Zoe)> FillForPurge()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var zoe = await AddPlayer("Zoé");
        var dao = new MatchDao(Db);
        void Match(GameType type, MatchStatus status, long createdAt, int throws)
        {
            var id = dao.InsertMatch(new MatchEntity { GameType = type, Status = status, CreatedAt = createdAt });
            dao.InsertMatchPlayers(
            [
                new MatchPlayerEntity { MatchId = id, PlayerId = adrien, OrderPosition = 1 },
                new MatchPlayerEntity { MatchId = id, PlayerId = laura, OrderPosition = 2 },
            ]);
            for (var index = 1; index <= throws; index++)
            {
                dao.InsertThrow(new ThrowEntity { MatchId = id, PlayerId = adrien, TurnIndex = 1, DartIndex = index, BaseValue = 20, Multiplier = 1 });
            }
        }

        Match(GameType.X01_501, MatchStatus.Completed, 1_000, 3);
        Match(GameType.X01_501, MatchStatus.InProgress, 2_000, 2);
        Match(GameType.Cricket, MatchStatus.Completed, 3_000, 4);
        Match(GameType.Killer, MatchStatus.Abandoned, 4_000, 1);
        return (adrien, laura, zoe);
    }

    [Fact]
    public async Task L_apercu_de_purge_compte_ce_que_le_filtre_va_supprimer()
    {
        await FillForPurge();

        Assert.Equal(new PurgePreview(4, 10, 0), await Repository.PreviewPurgeAsync(new PurgeFilter(), includePlayers: false));
        Assert.Equal(new PurgePreview(4, 10, 3), await Repository.PreviewPurgeAsync(new PurgeFilter(), includePlayers: true));
        Assert.Equal(
            new PurgePreview(2, 5, 0),
            await Repository.PreviewPurgeAsync(
                new PurgeFilter { GameTypes = new HashSet<GameType> { GameType.X01_501 } }, includePlayers: false));
        Assert.Equal(
            new PurgePreview(3, 9, 0),
            await Repository.PreviewPurgeAsync(
                new PurgeFilter { GameTypes = new HashSet<GameType> { GameType.X01_501, GameType.Cricket } }, false));
        Assert.Equal(
            new PurgePreview(2, 7, 0),
            await Repository.PreviewPurgeAsync(new PurgeFilter { OnlyCompleted = true }, false));
        // Les bornes de dates sont comprises.
        Assert.Equal(
            new PurgePreview(2, 6, 0),
            await Repository.PreviewPurgeAsync(new PurgeFilter { From = 2_000, To = 3_000 }, false));
        Assert.Equal(new PurgePreview(3, 7, 0), await Repository.PreviewPurgeAsync(new PurgeFilter { From = 2_000 }, false));
        Assert.Equal(new PurgePreview(1, 3, 0), await Repository.PreviewPurgeAsync(new PurgeFilter { To = 1_999 }, false));
        Assert.Equal(
            new PurgePreview(1, 4, 0),
            await Repository.PreviewPurgeAsync(
                new PurgeFilter { GameTypes = new HashSet<GameType> { GameType.Cricket, GameType.Killer }, OnlyCompleted = true }, false));
    }

    [Fact]
    public async Task Purger_les_parties_supprime_celles_du_filtre_et_leurs_lancers()
    {
        await FillForPurge();

        var deleted = await Repository.PurgeMatchesAsync(
            new PurgeFilter { GameTypes = new HashSet<GameType> { GameType.X01_501 }, OnlyCompleted = true });

        Assert.Equal(1, deleted);
        Assert.Equal(3, (await Repository.GetAllMatchesAsync()).Count);
        Assert.Equal(7, Count(Db, DartTables.Throws));
        Assert.Equal(6, Count(Db, DartTables.MatchPlayers));

        Assert.Equal(3, await Repository.PurgeMatchesAsync(new PurgeFilter()));
        Assert.Equal(0, Count(Db, DartTables.Throws));
        Assert.Equal(3, (await Repository.GetAllPlayersAsync()).Count);
    }

    [Fact]
    public async Task Purger_les_lancers_garde_les_parties_et_leur_composition()
    {
        await FillForPurge();

        var deleted = await Repository.PurgeThrowsAsync(new PurgeFilter { GameTypes = new HashSet<GameType> { GameType.Cricket } });

        Assert.Equal(4, deleted);
        Assert.Equal(4, (await Repository.GetAllMatchesAsync()).Count);
        Assert.Equal(8, Count(Db, DartTables.MatchPlayers));
        Assert.Equal(6, Count(Db, DartTables.Throws));
    }

    [Fact]
    public async Task Les_joueurs_orphelins_sont_ceux_qui_n_ont_joue_aucune_partie()
    {
        var (_, _, zoe) = await FillForPurge();

        Assert.Equal(1, await Repository.DeleteOrphanPlayersAsync());

        Assert.Null(await Repository.GetPlayerByIdAsync(zoe));
        Assert.Equal(["Adrien", "Laura"], (await Repository.GetAllPlayersAsync()).Select(player => player.Name));
    }

    [Fact]
    public async Task Supprimer_tous_les_joueurs_vide_aussi_ce_qui_depend_d_eux()
    {
        await FillForPurge();

        Assert.Equal(3, await Repository.DeleteAllPlayersAsync());

        Assert.Empty(await Repository.GetAllPlayersAsync());
        Assert.Equal(0, Count(Db, DartTables.MatchPlayers));
        Assert.Equal(0, Count(Db, DartTables.Throws));
        // Les parties elles-mêmes ne dépendent d'aucun joueur : elles restent, vides.
        Assert.Equal(4, (await Repository.GetAllMatchesAsync()).Count);
    }
}
