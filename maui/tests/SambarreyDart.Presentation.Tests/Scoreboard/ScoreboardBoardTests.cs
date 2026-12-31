using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Scoreboard;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

public class ScoreboardBoardTests
{
    private const string Color = "#FF00B0FF";
    private static readonly Dictionary<long, int> TwoTeams = new() { [1] = 1, [2] = 2, [3] = 1, [4] = 2 };

    private static ScoreboardUiState X01(long active, params int[] scores) => new()
    {
        ActivePlayerId = active,
        X01Players = scores.Select((score, i) => new PlayerGameState(i + 1, $"J{i + 1}", Color, score)).ToList(),
    };

    private static ScoreboardUiState Killer(GameType type, Dictionary<long, int>? teams = null, params (int Target, int Touches)[] players) => new()
    {
        GameType = type,
        ActivePlayerId = 1,
        TeamByPlayerId = teams ?? [],
        KillerPlayers = players.Select((p, i) => new KillerPlayerState(
            i + 1, $"J{i + 1}", Color, p.Target, p.Touches, p.Touches == 3, p.Touches == 0)).ToList(),
    };

    private static ScoreboardBoard Board(ScoreboardUiState state, bool keypadOnly = false, bool onTv = false) =>
        ScoreboardBoard.From(state, keypadOnly, onTv);

    [Fact]
    public void Nothing_is_shown_before_the_match_is_loaded() => Assert.Same(ScoreboardBoard.Empty, Board(new ScoreboardUiState()));

    [Fact]
    public void Rows_start_with_the_next_player_and_leave_out_the_active_one()
    {
        var board = Board(X01(3, 501, 400, 300, 200));

        Assert.Equal(300, board.Active!.Score);
        Assert.Equal([4L, 1L, 2L], board.Rows.Select(row => row.Key));
    }

    [Fact]
    public void Team_match_shows_one_score_per_team_and_never_names_the_thrower()
    {
        var state = new ScoreboardUiState
        {
            GameType = GameType.X01Team,
            ActivePlayerId = 3,
            TeamByPlayerId = TwoTeams,
            X01Players = X01(3, 81, 164, 81, 164).X01Players,
            AverageByPlayerId = new Dictionary<long, double> { [3] = 40 },
        };

        var board = Board(state);

        Assert.Equal(new TurnView("AU TOUR DE L'", "Équipe 1", "1", TeamPalette.ColorOf(1), "J1 + J3"), board.Active!.Turn);
        Assert.Null(board.Active.Average);
        var row = Assert.Single(board.Rows);
        Assert.Equal(("Équipe 2", "J2 + J4", 164), (row.Name, row.Members, row.Score));
    }

    [Theory]
    [InlineData(171, false)]
    [InlineData(170, true)]
    public void Checkout_line_appears_in_the_finishing_zone_even_without_a_way_out(int score, bool shown) =>
        Assert.Equal(shown, Board(X01(1, score, 501)).Active!.Checkout is not null);

    [Fact]
    public void Two_boards_of_the_same_state_are_equal_so_nothing_is_redrawn()
    {
        ScoreboardUiState Cricket() => new()
        {
            GameType = GameType.Cricket,
            ActivePlayerId = 1,
            CricketPlayers = [new CricketPlayerState(1, "J1", Color, 20), new CricketPlayerState(2, "J2", Color)],
        };

        Assert.Equal(Board(Cricket()).Columns, Board(Cricket()).Columns);
        Assert.Equal(Board(X01(1, 40, 501)).Active, Board(X01(1, 40, 501)).Active);
    }

    [Fact]
    public void Cricket_duo_has_one_column_per_team()
    {
        var board = Board(new ScoreboardUiState
        {
            GameType = GameType.CricketTeam,
            ActivePlayerId = 2,
            TeamByPlayerId = TwoTeams,
            CricketPlayers = Enumerable.Range(1, 4).Select(i => new CricketPlayerState(i, $"J{i}", Color)).ToList(),
        });

        Assert.Equal([("J1 + J3", false), ("J2 + J4", true)], board.Columns.Select(column => (column.Title, column.IsActive)));
    }

    [Fact]
    public void Killer_status_depends_on_the_variant()
    {
        (int, int)[] players = [(14, 3), (7, 2), (3, 0)];

        Assert.Equal([KillerStatus.Killer, KillerStatus.Climbing, KillerStatus.Eliminated],
            Board(Killer(GameType.Killer, null, players)).KillerCards.Select(card => card.Status));
        Assert.Equal([KillerStatus.Lives, KillerStatus.Lives, KillerStatus.Eliminated],
            Board(Killer(GameType.KillerCompetitive, null, players)).KillerCards.Select(card => card.Status));
    }

    [Fact]
    public void Killer_duo_keeps_a_team_in_play_while_one_number_stands()
    {
        var state = Killer(GameType.KillerCompetitiveTeam, TwoTeams, (14, 0), (7, 0), (3, 6), (9, 0));

        var teams = Board(state).KillerTeams;

        Assert.Equal([(6, false), (0, true)], teams.Select(team => (team.TotalLives, team.IsOut)));
        Assert.Equal("N° 3", Board(state, keypadOnly: true).Strip!.Headline);
    }

    [Fact]
    public void Draw_phase_replaces_board_and_keypad_and_never_offers_a_taken_number()
    {
        var state = Killer(GameType.Killer, null, (14, 1), (0, 1));

        var board = Board(state, keypadOnly: true, onTv: true);

        Assert.Null(board.Strip);
        Assert.Equal(2, board.Draw!.PlayerId);
        Assert.Equal("J1", board.Draw.Cells[13].Owner);
        for (var seed = 0; seed < 200; seed++) Assert.NotEqual(14, board.Draw.PickFreeNumber(new Random(seed)));
    }

    [Fact]
    public void Keypad_only_prepares_the_strip_and_says_where_the_scores_are()
    {
        var onTv = Board(X01(1, 81, 501), keypadOnly: true, onTv: true);

        Assert.Equal("81", onTv.Strip!.Headline);
        Assert.Null(onTv.Active);
        Assert.StartsWith("Les scores sont sur la télé", onTv.Subtitle);
        Assert.StartsWith("Sortie en double", Board(X01(1, 81, 501), keypadOnly: true).Subtitle);
    }

    [Fact]
    public void Victory_names_the_team_and_its_members()
    {
        var victory = Board(new ScoreboardUiState
        {
            GameType = GameType.X01Team,
            ActivePlayerId = 1,
            TeamByPlayerId = TwoTeams,
            X01Players = X01(1, 0, 164, 0, 164).X01Players,
            Winner = new PlayerEntity { Id = 1, Name = "J1", AvatarColorHex = Color },
            WinningTeamNumber = 1,
        }).Victory!;

        Assert.Equal(("VICTOIRE !", "ÉQUIPE 1", "J1 + J3", "Remporte la partie !"),
            (victory.Title, victory.Winner, victory.Members, victory.Sentence));
    }
}
