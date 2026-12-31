using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>Ébauche : charge et rejoue la partie. Remplacée par la version complète (sons, télé, clôture).</summary>
public sealed class ScoreboardViewModel(DartRepository repository)
{
    private long _matchId;

    /// <summary>Levé après chaque changement de <see cref="State"/>.</summary>
    public event Action? Changed;

    public ScoreboardUiState State { get; private set; } = new();

    public async Task LoadAsync(long matchId)
    {
        _matchId = matchId;
        await ReloadAsync();
    }

    public async Task RegisterThrowAsync(int baseValue, int multiplier)
    {
        await repository.RegisterThrowAsync(
            _matchId, State.ActivePlayerId, State.TurnIndex, State.CurrentTurnDarts.Count + 1, baseValue, multiplier, false);
        await ReloadAsync();
    }

    /// <summary>Solde la volée en cours en ratés.</summary>
    public async Task RegisterTripleMissAsync()
    {
        for (var remaining = 3 - State.CurrentTurnDarts.Count; remaining > 0; remaining--) await RegisterThrowAsync(0, 1);
    }

    public async Task UndoLastThrowAsync()
    {
        await repository.UndoLastThrowAsync(_matchId);
        await ReloadAsync();
    }

    public async Task AssignKillerTargetNumberAsync(long playerId, int targetNumber)
    {
        await repository.SetKillerTargetNumberAsync(_matchId, playerId, targetNumber);
        await ReloadAsync();
    }

    public void DismissKillerAlert() => Changed?.Invoke();

    public Task DeleteMatchAsync() => repository.DeleteMatchAsync(_matchId);

    /// <summary>À appeler en quittant la partie : rend son écran d'attente à la télé.</summary>
    public void Close()
    {
    }

    private async Task ReloadAsync()
    {
        var match = await repository.GetMatchByIdAsync(_matchId);
        var matchPlayers = await repository.GetMatchPlayersAsync(_matchId);
        var players = (await repository.GetAllPlayersAsync()).ToDictionary(player => player.Id);
        var throws = await repository.GetMatchThrowsAsync(_matchId);
        if (match is null) return;

        var teams = matchPlayers.Where(p => p.TeamNumber > 0).ToDictionary(p => p.PlayerId, p => p.TeamNumber);
        var opponents = teams.Count > 0 ? teams.Values.Distinct().Count() : matchPlayers.Count;
        var result = GameReplay.Replay(
            new ReplayConfig(match.GameType, match.StartingScore, match.DoubleOut),
            matchPlayers.Select(p => new ReplayPlayer(
                p.PlayerId, players[p.PlayerId].Name, players[p.PlayerId].AvatarColorHex, p.KillerTargetNumber)).ToList(),
            throws.Select(t => new ReplayThrow(t.PlayerId, t.BaseValue, t.Multiplier)).ToList(),
            opponents > 2,
            teams);

        State = new ScoreboardUiState
        {
            MatchId = _matchId,
            GameType = match.GameType,
            StartingScore = match.StartingScore,
            DoubleOut = match.DoubleOut,
            IsCutThroat = opponents > 2,
            X01Players = result.X01Players,
            CricketPlayers = result.CricketPlayers,
            KillerPlayers = result.KillerPlayers,
            ActivePlayerId = result.ActivePlayerId,
            CurrentTurnDarts = result.CurrentTurnDarts,
            TurnIndex = result.TurnIndex,
            BustMessage = result.BustMessage,
            Winner = result.WinnerId is { } id ? players[id] : null,
            WinningTeamNumber = result.WinningTeamNumber,
            TeamByPlayerId = teams,
        };
        Changed?.Invoke();
    }
}
