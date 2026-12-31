using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Scoreboard;
using static SambarreyDart.Presentation.Tests.Scoreboard.ScoreboardHarness;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

public sealed class ScoreboardViewModelTests
{
    private readonly ScoreboardHarness _h = new();

    // ------------------------------------------------------------- JEUX

    [Fact]
    public async Task X01_plays_to_victory_and_freezes_the_result()
    {
        await _h.StartAsync(GameType.X01_301, 101, doubleOut: true);

        _h.Throw("T20 1 0");
        Assert.Equal(_h.PlayerIds[1], _h.State.ActivePlayerId);
        _h.Throw("5 5 5 D20");
        await _h.ViewModel.WhenSavedAsync();

        Assert.Equal("Camille", _h.State.Winner?.Name);
        var match = await _h.Repository.GetMatchByIdAsync(_h.MatchId);
        Assert.Equal(MatchStatus.Completed, match!.Status);
        Assert.Equal(_h.PlayerIds[0], match.WinnerPlayerId);
        var players = await _h.Repository.GetMatchPlayersAsync(_h.MatchId);
        Assert.Equal([1, 2], players.Select(p => p.FinalRank));
        Assert.Equal([true, false], players.Select(p => p.IsWinner));
    }

    [Fact]
    public async Task X01_duo_shares_the_score_and_the_victory()
    {
        await _h.StartAsync(GameType.X01Team, 60, names: ["Camille", "Jules", "Hugo", "Zoé"], teams: [1, 2, 1, 2]);

        _h.Throw("10 10 10 1 1 1 10 D10");
        await _h.ViewModel.WhenSavedAsync();

        Assert.Equal(1, _h.State.WinningTeamNumber);
        Assert.Equal(["Camille", "Hugo"], _h.State.WinningTeamMemberNames());
        var players = await _h.Repository.GetMatchPlayersAsync(_h.MatchId);
        Assert.Equal([1, 2, 1, 2], players.Select(p => p.FinalRank));
        Assert.Equal([true, false, true, false], players.Select(p => p.IsWinner));
        Assert.Equal("Équipe 1", Assert.Single(_h.Audio.Events.OfType<GameSoundEvent.Victory>()).PlayerName);
        Assert.Equal(new CastEvent.Victory("Équipe 1", "Camille + Hugo"), _h.Cast.Sent[^1].Event);
    }

    [Theory]
    [InlineData(2, false, "Cricket")]
    [InlineData(3, true, "Cricket cut-throat")]
    public async Task Cricket_is_cut_throat_beyond_two_players(int count, bool isCutThroat, string title)
    {
        await _h.StartAsync(GameType.Cricket, names: new[] { "Camille", "Jules", "Hugo" }[..count]);
        Assert.Equal(isCutThroat, _h.State.IsCutThroat);
        Assert.Equal(title, _h.State.MatchTitle);
    }

    [Fact]
    public async Task Cricket_plays_to_victory()
    {
        await _h.StartAsync(GameType.Cricket);
        _h.Throw("T20 T19 T18 0 0 0 T17 T16 T15 0 0 0 D25 25");
        await _h.ViewModel.WhenSavedAsync();

        Assert.Equal("Camille", _h.State.Winner?.Name);
        Assert.Empty(_h.State.CheckoutOptions);
        Assert.Empty(_h.State.AverageByPlayerId);
        Assert.Equal(MatchStatus.Completed, (await _h.Repository.GetMatchByIdAsync(_h.MatchId))!.Status);
    }

    [Fact]
    public async Task Cricket_duo_counts_teams_as_opponents()
    {
        await _h.StartAsync(GameType.CricketTeam, names: ["Camille", "Jules", "Hugo", "Zoé"], teams: [1, 2, 1, 2]);
        _h.Throw("T20 0 0");

        Assert.False(_h.State.IsCutThroat);
        Assert.Equal([3, 0, 3, 0], _h.State.CricketPlayers.Select(p => p.MarksOf(20)));
        Assert.Equal("Équipe 2", _h.State.ActiveTurnName);
    }

    [Fact]
    public async Task Killer_draws_numbers_then_announces_the_killer_and_records_eliminations()
    {
        await _h.StartAsync(GameType.Killer, names: ["Camille", "Jules", "Hugo"]);
        Assert.True(_h.State.IsKillerDrawPhase);
        _h.Throw("20");
        Assert.Empty(_h.Audio.Events);

        for (var i = 0; i < 3; i++) await _h.ViewModel.AssignKillerTargetNumberAsync(_h.PlayerIds[i], i + 1);
        Assert.False(_h.State.IsKillerDrawPhase);

        _h.Throw("T1");
        Assert.Equal(new KillerAlert.BecameKiller("Camille"), _h.State.KillerAlert);
        Assert.Equal(new CastEvent.BecameKiller("Camille"), _h.Cast.Sent[^1].Event);
        _h.ViewModel.DismissKillerAlert();
        Assert.Null(_h.State.KillerAlert);

        var guard = 0;
        while (_h.State.Winner is null && guard++ < 60)
        {
            var isCamille = _h.State.ActivePlayerName == "Camille";
            var victim = _h.State.KillerPlayers.Skip(1).First(p => !p.IsEliminated).TargetNumber;
            _h.Throw(isCamille ? $"T{victim}" : "0");
        }

        await _h.ViewModel.WhenSavedAsync();
        Assert.Equal("Camille", _h.State.Winner?.Name);
        // Une sortie annoncée ; la seconde est aussi la victoire, et c'est elle qu'on retient.
        Assert.Equal("Jules", Assert.Single(_h.Audio.Events.OfType<GameSoundEvent.Eliminated>()).PlayerName);
        Assert.Single(_h.Audio.Events.OfType<GameSoundEvent.Victory>());

        var players = await _h.Repository.GetMatchPlayersAsync(_h.MatchId);
        Assert.Equal([1, 2, 3], players.Select(p => p.KillerTargetNumber));
        Assert.Equal([2, 0, 0], players.Select(p => p.KillerEliminations));
        Assert.Equal([false, true, true], players.Select(p => p.WasEliminated));
        Assert.Equal([1, 3, 2], players.Select(p => p.FinalRank));
    }

    [Fact]
    public async Task Competitive_killer_never_announces_a_killer()
    {
        await _h.StartAsync(GameType.KillerCompetitive, names: ["Camille", "Jules", "Hugo"], targets: [1, 2, 3]);
        _h.Throw("T2 T2");
        Assert.Equal(new KillerAlert.Eliminated("Jules"), _h.State.KillerAlert);
        Assert.Empty(_h.Audio.Events.OfType<GameSoundEvent.BecameKiller>());
    }

    [Fact]
    public async Task Competitive_killer_duo_announces_a_team_only_once_it_is_out()
    {
        await _h.StartAsync(
            GameType.KillerCompetitiveTeam,
            names: ["Camille", "Jules", "Hugo", "Zoé", "Rose", "Oscar"], teams: [1, 2, 3, 1, 2, 3], targets: [1, 2, 3, 4, 5, 6]);

        _h.Throw("T2 T2 0");
        Assert.True(_h.State.KillerPlayers[1].IsEliminated);
        Assert.Null(_h.State.KillerAlert);

        _h.Throw("0 0 0 T5 T5");
        Assert.Equal(new KillerAlert.Eliminated("Équipe 2"), _h.State.KillerAlert);
    }

    // ------------------------------------------------------------- DÉRIVÉS

    [Fact]
    public async Task Checkout_follows_each_dart()
    {
        await _h.StartAsync(GameType.X01_301, 100, doubleOut: true);
        Assert.Equal(CheckoutHelper.GetCheckoutOptions(100), _h.State.CheckoutOptions);
        _h.Throw("T20");
        Assert.Equal("D20", _h.State.CheckoutOptions[0]);
        Assert.Equal(CheckoutHelper.GetCheckoutOptions(40, 2), _h.State.CheckoutOptions);
    }

    [Fact]
    public async Task Averages_count_busted_darts_but_not_their_points()
    {
        await _h.StartAsync(GameType.X01_301, 101);
        Assert.Empty(_h.State.LastTurnByPlayerId);

        _h.Throw("20 20 20");
        Assert.Equal(60, _h.State.LastTurnByPlayerId[_h.PlayerIds[0]]);
        Assert.False(_h.State.LastTurnByPlayerId.ContainsKey(_h.PlayerIds[1]));

        _h.Throw("1 1 1 10 T20");
        Assert.NotNull(_h.State.BustMessage);
        // Le joueur suivant a la main : le message nomme celui qui a raté.
        var thrower = _h.State.X01Players.Single(player => player.PlayerId == _h.PlayerIds[0]).Name;
        Assert.StartsWith($"{thrower} · Bust", ScoreboardBoard.From(_h.State, keypadOnly: false, onTv: false).Active!.Bust);
        Assert.StartsWith($"{thrower} · Bust", ScoreboardBoard.From(_h.State, keypadOnly: true, onTv: true).Strip!.Bust);
        Assert.Equal(0, _h.State.LastTurnByPlayerId[_h.PlayerIds[0]]);
        Assert.Equal(60 * 3.0 / 5, _h.State.AverageByPlayerId[_h.PlayerIds[0]], 6);

        // Volée en cours : dans la moyenne, pas encore dans la dernière volée.
        _h.Throw("20");
        Assert.Equal(3, _h.State.LastTurnByPlayerId[_h.PlayerIds[1]]);
        Assert.Equal(23 * 3.0 / 4, _h.State.AverageByPlayerId[_h.PlayerIds[1]], 6);

        await _h.ViewModel.WhenSavedAsync();
        Assert.Equal([false, false, false, false, false, false, false, true, false], (await _h.StoredThrowsAsync()).Select(t => t.IsBust));
    }

    // ------------------------------------------------------------- SONS

    [Fact]
    public async Task Sounds_come_in_order_when_the_turn_changes()
    {
        await _h.StartAsync(GameType.X01_501);
        var jules = (await _h.Repository.GetPlayerByIdAsync(_h.PlayerIds[1]))!;
        await _h.Repository.UpdatePlayerAsync(jules with { TurnAnnouncement = "  Place à Jules  " });
        await _h.ViewModel.LoadAsync(_h.MatchId);

        _h.Throw("T20 20 5");

        Assert.Equal(
            new GameSoundEvent[]
            {
                new GameSoundEvent.ThrowRegistered("Camille", new DartThrowDisplay(20, 3)),
                new GameSoundEvent.ThrowRegistered("Camille", new DartThrowDisplay(20, 1)),
                new GameSoundEvent.ThrowRegistered("Camille", new DartThrowDisplay(5, 1)),
                new GameSoundEvent.TurnFinished("Camille", 85, false),
                new GameSoundEvent.TurnStarted("Jules", "Place à Jules"),
            },
            _h.Audio.Events);
    }

    [Fact]
    public async Task A_bust_sounds_before_the_empty_turn()
    {
        await _h.StartAsync(GameType.X01_301, 50);
        _h.Throw("T20");
        Assert.Equal(
            new GameSoundEvent[]
            {
                new GameSoundEvent.ThrowRegistered("Camille", new DartThrowDisplay(20, 3)),
                new GameSoundEvent.Bust("Camille"),
                new GameSoundEvent.TurnFinished("Camille", 0, true),
                new GameSoundEvent.TurnStarted("Jules"),
            },
            _h.Audio.Events);
    }

    [Fact]
    public async Task Triple_miss_is_one_announcement_and_three_darts()
    {
        await _h.StartAsync(GameType.X01_501);
        await _h.ViewModel.RegisterTripleMissAsync();
        Assert.Equal(new GameSoundEvent.TripleMiss("Camille"), _h.Audio.Events[0]);
        Assert.Single(_h.Audio.Events.OfType<GameSoundEvent.TurnStarted>());

        _h.Audio.Events.Clear();
        _h.Throw("20");
        await _h.ViewModel.RegisterTripleMissAsync();
        // Volée entamée : on solde deux ratés, annoncés comme un raté.
        Assert.Equal(new GameSoundEvent.ThrowRegistered("Jules", new DartThrowDisplay(0, 1)), _h.Audio.Events[1]);
        Assert.Equal("Camille", _h.State.ActivePlayerName);

        await _h.ViewModel.WhenSavedAsync();
        Assert.Equal([1, 2, 3, 1, 2, 3], (await _h.StoredThrowsAsync()).Select(t => t.DartIndex));
    }

    // ------------------------------------------------------------- ANNULATION

    [Fact]
    public async Task Undo_after_victory_reopens_the_match_and_lets_it_be_won_again()
    {
        await _h.StartAsync(GameType.X01_301, 40);
        _h.Throw("D20");
        await _h.ViewModel.WhenSavedAsync();
        await WaitForAsync(() => _h.Publisher.Published.Count == 1);
        _h.Throw("20");
        Assert.Single(await _h.StoredThrowsAsync());

        _h.Audio.Events.Clear();
        await _h.ViewModel.UndoLastThrowAsync();
        Assert.Null(_h.State.Winner);
        Assert.Equal(40, _h.State.ActivePlayerRemainingScore);
        Assert.Equal([GameSoundEvent.UndoPerformed.Instance], _h.Audio.Events);
        Assert.Null(_h.Cast.Sent[^1].Event);

        await _h.ViewModel.WhenSavedAsync();
        var match = await _h.Repository.GetMatchByIdAsync(_h.MatchId);
        Assert.Equal(MatchStatus.InProgress, match!.Status);
        Assert.All(await _h.Repository.GetMatchPlayersAsync(_h.MatchId), p => Assert.Equal(0, p.FinalRank));
        await WaitForAsync(() => _h.Publisher.Published.Count == 2);

        _h.Throw("D20");
        await _h.ViewModel.WhenSavedAsync();
        Assert.Single(_h.Audio.Events.OfType<GameSoundEvent.Victory>());
        Assert.Equal(MatchStatus.Completed, (await _h.Repository.GetMatchByIdAsync(_h.MatchId))!.Status);
    }

    [Fact]
    public async Task Undo_crosses_turns_without_announcing_anything()
    {
        await _h.StartAsync(GameType.Killer, targets: [1, 2]);
        _h.Throw("T1 0 0");
        _h.Audio.Events.Clear();

        await _h.ViewModel.UndoLastThrowAsync();
        Assert.Equal("Camille", _h.State.ActivePlayerName);
        Assert.Null(_h.State.KillerAlert);
        Assert.Equal([GameSoundEvent.UndoPerformed.Instance], _h.Audio.Events);
    }

    [Fact]
    public async Task Undo_on_an_empty_match_changes_nothing()
    {
        await _h.StartAsync(GameType.X01_501);
        await _h.ViewModel.UndoLastThrowAsync();
        Assert.Equal("Camille", _h.State.ActivePlayerName);
        Assert.Equal(501, _h.State.ActivePlayerRemainingScore);
    }

    // ------------------------------------------------- RAPIDITÉ ET BASE

    [Fact]
    public async Task Taps_show_at_once_and_are_stored_in_order_even_while_the_database_is_busy()
    {
        await _h.StartAsync(GameType.X01_501);
        var busy = new TaskCompletionSource();
        _ = _h.Queue.RunAsync(() => busy.Task);
        var changes = 0;
        _h.ViewModel.Changed += () => changes++;

        _h.Throw("20 19 18 17 16 15 14");
        await _h.ViewModel.UndoLastThrowAsync();
        _h.Throw("13");
        Assert.Equal(9, changes);
        Assert.Equal([501 - 57 - 13, 501 - 48], _h.State.X01Players.Select(p => p.RemainingScore));
        Assert.Empty(await _h.StoredThrowsAsync());

        // Partie quittée puis rouverte aussitôt : rien n'est perdu.
        _h.ViewModel.Close();
        var reopened = _h.NewViewModel();
        var loading = reopened.LoadAsync(_h.MatchId);
        Assert.False(loading.IsCompleted);
        busy.SetResult();
        await loading;

        var stored = await _h.StoredThrowsAsync();
        Assert.Equal([20, 19, 18, 17, 16, 15, 13], stored.Select(t => t.BaseValue));
        var (camille, jules) = (_h.PlayerIds[0], _h.PlayerIds[1]);
        Assert.Equal([camille, camille, camille, jules, jules, jules, camille], stored.Select(t => t.PlayerId));
        Assert.Equal([1, 1, 1, 1, 1, 1, 2], stored.Select(t => t.TurnIndex));
        Assert.Equal([1, 2, 3, 1, 2, 3, 1], stored.Select(t => t.DartIndex));
        Assert.Equal(501 - 57 - 13, reopened.State.ActivePlayerRemainingScore);
    }

    [Fact]
    public async Task A_tap_made_during_a_reload_is_not_erased()
    {
        await _h.StartAsync(GameType.X01_501);
        var busy = new TaskCompletionSource();
        _ = _h.Queue.RunAsync(() => busy.Task);
        var loading = _h.ViewModel.LoadAsync(_h.MatchId);
        _h.Throw("20");
        busy.SetResult();
        await loading;
        Assert.Equal(481, _h.State.ActivePlayerRemainingScore);
    }

    [Fact]
    public async Task A_failed_write_drops_what_followed_and_resyncs_with_the_database()
    {
        await _h.StartAsync(GameType.X01_501);
        _h.FailInsertsOf(7);
        _h.Throw("20 7 5 1");

        await WaitForAsync(() => _h.Dialogs.Toasts.Count == 1);
        Assert.Equal([20], (await _h.StoredThrowsAsync()).Select(t => t.BaseValue));
        Assert.Equal(481, _h.State.ActivePlayerRemainingScore);
        Assert.Equal("Camille", _h.State.ActivePlayerName);

        _h.Throw("5 1 3");
        await _h.ViewModel.WhenSavedAsync();
        var stored = await _h.StoredThrowsAsync();
        Assert.Equal([20, 5, 1, 3], stored.Select(t => t.BaseValue));
        Assert.Equal([1, 2, 3, 1], stored.Select(t => t.DartIndex));
        Assert.Equal(_h.PlayerIds[1], stored[^1].PlayerId);
    }

    [Fact]
    public async Task A_completion_that_keeps_failing_does_not_loop()
    {
        await _h.StartAsync(GameType.X01_301, 40);
        _h.Execute("CREATE TRIGGER fail_end BEFORE UPDATE ON matches BEGIN SELECT RAISE(ABORT, 'panne'); END");
        _h.Throw("D20");
        await WaitForAsync(() => _h.Dialogs.Toasts.Count == 1);
        await Task.Delay(100);
        Assert.Single(_h.Dialogs.Toasts);
        Assert.NotNull(_h.State.Winner);

        // Rouvrir la partie la clôt pour de bon.
        _h.Execute("DROP TRIGGER fail_end");
        await _h.ViewModel.LoadAsync(_h.MatchId);
        await _h.ViewModel.WhenSavedAsync();
        Assert.Equal(MatchStatus.Completed, (await _h.Repository.GetMatchByIdAsync(_h.MatchId))!.Status);
    }

    [Fact]
    public async Task Opening_a_finished_match_does_not_celebrate_or_close_it_again()
    {
        await _h.StartAsync(GameType.X01_301, 40);
        _h.Throw("D20");
        await _h.ViewModel.WhenSavedAsync();
        var endedAt = (await _h.Repository.GetMatchByIdAsync(_h.MatchId))!.EndedAt;
        await WaitForAsync(() => _h.Publisher.Published.Count == 1);
        _h.Audio.Events.Clear();

        var reopened = _h.NewViewModel();
        await reopened.LoadAsync(_h.MatchId);
        await reopened.WhenSavedAsync();
        Assert.NotNull(reopened.State.Winner);
        Assert.Empty(_h.Audio.Events);
        Assert.Null(_h.Cast.Sent[^1].Event);
        Assert.Equal(endedAt, (await _h.Repository.GetMatchByIdAsync(_h.MatchId))!.EndedAt);
    }

    // ------------------------------------------------- TÉLÉ ET CLASSEMENT

    [Fact]
    public async Task The_tv_gets_every_state_and_is_released_on_close()
    {
        await _h.StartAsync(GameType.X01_301, 40, names: ["Adrien", "Jules"]);
        _h.Throw("20 20");
        Assert.Equal([null, new CastEvent.Victory("Adrien", IsKing: true)], _h.Cast.Sent.Select(s => s.Event));
        Assert.Same(_h.State, _h.Cast.Sent[^1].State);
        _h.ViewModel.Close();
        Assert.Equal(1, _h.Cast.Releases);
    }

    [Fact]
    public async Task Closing_while_loading_does_not_take_the_tv_back()
    {
        await _h.StartAsync(GameType.X01_501);
        var loading = _h.ViewModel.LoadAsync(_h.MatchId);
        _h.ViewModel.Close();
        await loading;
        Assert.Empty(_h.Cast.Sent);
    }

    [Fact]
    public async Task Deleting_waits_for_pending_writes_then_releases_the_tv()
    {
        await _h.StartAsync(GameType.X01_501);
        _h.Throw("20 20");
        await _h.ViewModel.DeleteMatchAsync();
        _h.Throw("20");
        await _h.ViewModel.WhenSavedAsync();
        Assert.Null(await _h.Repository.GetMatchByIdAsync(_h.MatchId));
        Assert.Empty(await _h.StoredThrowsAsync());
        Assert.Equal(1, _h.Cast.Releases);
        Assert.Empty(_h.Dialogs.Toasts);
    }

    [Fact]
    public async Task The_tablet_publishes_the_finished_match_without_forcing()
    {
        await _h.StartAsync(GameType.X01_301, 40);
        _h.Throw("D20");
        await WaitForAsync(() => _h.Publisher.Published.Count == 1);
        var (players, force) = _h.Publisher.Published[0];
        Assert.False(force);
        Assert.Equal(1L, players.Single(p => (string)p["name"]! == "Camille")["totalWins"]);
    }

    [Fact]
    public async Task A_phone_never_publishes()
    {
        _h.Device.SmallestScreenWidth = 390;
        await _h.StartAsync(GameType.X01_301, 40);
        _h.Throw("D20");
        await _h.ViewModel.WhenSavedAsync();
        await Task.Delay(100);
        Assert.Empty(_h.Publisher.Published);
    }
}
