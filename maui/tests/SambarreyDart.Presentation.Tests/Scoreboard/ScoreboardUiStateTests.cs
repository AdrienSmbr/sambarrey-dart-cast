using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Scoreboard;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

public sealed class ScoreboardUiStateTests
{
    private static ScoreboardUiState Duo(long active = 1, int? winner = null) => new()
    {
        GameType = GameType.X01Team,
        X01Players =
            [new(1, "Camille", "#FF6D00", 301), new(2, "Jules", "#FF6D00", 301), new(3, "Hugo", "#FF6D00", 301), new(4, "Zoé", "#FF6D00", 301)],
        ActivePlayerId = active,
        TeamByPlayerId = new Dictionary<long, int> { [1] = 2, [2] = 1, [3] = 2, [4] = 1 },
        WinningTeamNumber = winner,
    };

    [Fact]
    public void A_duo_announces_the_team_and_its_color()
    {
        var state = Duo(active: 3);
        Assert.Equal("Équipe 2", state.ActiveTurnName);
        Assert.Equal("2", state.ActiveTurnInitial);
        Assert.Equal(TeamPalette.ColorOf(2), state.ActiveTurnColorHex);
        Assert.Equal("AU TOUR DE L'", state.ActiveTurnPrefix);
    }

    [Fact]
    public void Teams_are_listed_once_in_throwing_order()
    {
        var state = Duo();
        Assert.Equal([2, 1], state.TeamNumbers);
        Assert.Same(state.TeamNumbers, state.TeamNumbers);
    }

    [Fact]
    public void A_victory_names_the_whole_team_and_nobody_in_solo()
    {
        Assert.Equal(["Jules", "Zoé"], Duo(winner: 1).WinningTeamMemberNames());
        Assert.Empty(Duo().WinningTeamMemberNames());
    }

    [Fact]
    public void Outside_a_duo_the_player_is_announced()
    {
        var state = new ScoreboardUiState
        {
            GameType = GameType.Killer,
            KillerPlayers = [new(9, "Rose", "#FF43A047", 0), new(10, "Oscar", "#FF43A047", 4)],
            ActivePlayerId = 9,
        };
        Assert.Equal("Rose", state.ActiveTurnName);
        Assert.Equal("#FF43A047", state.ActiveTurnColorHex);
        Assert.Null(state.ActiveTeamNumber);
        Assert.Empty(state.TeamNumbers);
        Assert.True(state.IsKillerDrawPhase);
    }
}
