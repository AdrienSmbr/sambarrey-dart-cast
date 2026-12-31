using System.Text.Json.Nodes;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Scoreboard;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

/// <summary>Ce qui ne se verrait que sur la télé : la page déjà en ligne lit exactement ces champs.</summary>
public sealed class CastPayloadTests
{
    private static readonly Dictionary<long, int> Teams = new() { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };

    private static JsonObject Parse(ScoreboardUiState state, CastEvent? gameEvent = null) =>
        JsonNode.Parse(CastPayload.State(state, gameEvent))!.AsObject();

    private static ScoreboardUiState KillerDuo(bool firstIsOut = false) => new()
    {
        GameType = GameType.KillerCompetitiveTeam,
        KillerPlayers =
        [
            new(1, "Camille", "#FF7E57C2", 1, firstIsOut ? 0 : 5, IsEliminated: firstIsOut), new(3, "Hugo", "#FF7E57C2", 3, 5),
            new(2, "Jules", "#FF7E57C2", 2, 5), new(4, "Zoé", "#FF7E57C2", 4, 5),
        ],
        ActivePlayerId = 1,
        TeamByPlayerId = Teams,
    };

    [Fact]
    public void X01_message_is_exactly_the_documented_one()
    {
        var state = new ScoreboardUiState
        {
            GameType = GameType.X01_301,
            StartingScore = 301,
            TurnIndex = 4,
            X01Players = [new(1, "Zoé", "#FF7E57C2", 101), new(2, "Jules", "", 260)],
            ActivePlayerId = 1,
            CurrentTurnDarts = [new(20, 3), new(0, 1)],
            CheckoutOptions = ["T20 D20", "20 T20 D10"],
        };

        Assert.Equal(
            """
            {"type":"state","mode":"x01","matchTitle":"301","turnIndex":4,"isCompetitive":false,"activePlayerId":1,
            "activePlayerName":"Zoé","activePlayerInitial":"Zoé","activeTeamNumber":null,"activePlayerColor":"#7E57C2",
            "activePlayerRemainingScore":101,"checkout":["T20 D20","20 T20 D10"],"bustMessage":null,
            "currentDarts":[{"label":"T20","points":60},{"label":"RATÉ","points":0}],
            "players":[{"id":1,"name":"Zoé","color":"#7E57C2","isActive":true,"score":101},
            {"id":2,"name":"Jules","color":"#FFB300","isActive":false,"score":260}]}
            """.ReplaceLineEndings(""),
            CastPayload.State(state));
    }

    [Fact]
    public void X01_sends_the_average_and_last_turn_of_players_who_have_thrown()
    {
        var players = Parse(new ScoreboardUiState
        {
            GameType = GameType.X01_301,
            X01Players = [new(1, "Zoé", "", 101), new(2, "Jules", "", 301)],
            AverageByPlayerId = new Dictionary<long, double> { [1] = 66.666 },
            LastTurnByPlayerId = new Dictionary<long, int> { [1] = 60 },
        })["players"]!;

        Assert.Equal(66.7, (double)players[0]!["average"]!);
        Assert.Equal(60, (int)players[0]!["lastTurn"]!);
        Assert.Null(players[1]!["average"]);
        Assert.Null(players[1]!["lastTurn"]);
    }

    [Fact]
    public void X01_duo_sends_one_card_per_team_with_the_shared_score()
    {
        var json = Parse(new ScoreboardUiState
        {
            GameType = GameType.X01Team,
            StartingScore = 301,
            X01Players = [new(1, "Camille", "#FF7E57C2", 301), new(2, "Jules", "#FFEC407A", 301), new(3, "Hugo", "#FF26A69A", 260), new(4, "Zoé", "#FF42A5F5", 260)],
            ActivePlayerId = 1,
            TeamByPlayerId = Teams,
        });

        Assert.Equal("301 duo", (string)json["matchTitle"]!);
        Assert.Equal("Équipe 1", (string)json["activePlayerName"]!);
        Assert.Equal("1", (string)json["activePlayerInitial"]!);
        Assert.Equal(1, (int)json["activeTeamNumber"]!);
        Assert.Equal("#1E88E5", (string)json["activePlayerColor"]!);

        var players = json["players"]!.AsArray();
        Assert.Equal([-1, -2], players.Select(p => (int)p!["id"]!));
        Assert.Equal([301, 260], players.Select(p => (int)p!["score"]!));
        Assert.Equal([true, false], players.Select(p => (bool)p!["isActive"]!));
        // Aucun membre n'est désigné comme lanceur.
        Assert.Equal(
            """[{"id":1,"name":"Camille","color":"#7E57C2"},{"id":2,"name":"Jules","color":"#EC407A"}]""",
            players[0]!["members"]!.ToJsonString());
    }

    [Fact]
    public void Killer_duo_keeps_each_number_and_its_lives()
    {
        var team = Parse(KillerDuo())["players"]![0]!;
        Assert.Equal([1, 2], team["members"]!.AsArray().Select(m => (int)m!["targetNumber"]!));
        Assert.Equal([5, 5], team["members"]!.AsArray().Select(m => (int)m!["lives"]!));
        Assert.Equal(10, (int)team["lives"]!);

        // Un chiffre abattu ne sort pas son équipe.
        team = Parse(KillerDuo(firstIsOut: true))["players"]![0]!;
        Assert.False((bool)team["isEliminated"]!);
        Assert.Equal([true, false], team["members"]!.AsArray().Select(m => (bool)m!["isEliminated"]!));
    }

    [Fact]
    public void Killer_solo_sends_bars_and_lives_without_members()
    {
        var json = Parse(new ScoreboardUiState
        {
            GameType = GameType.Killer,
            KillerPlayers = [new(1, "Camille", "#FF7E57C2", 7, 3, IsKiller: true)],
            ActivePlayerId = 1,
        });
        Assert.Equal("killer", (string)json["mode"]!);
        Assert.Equal(
            """{"id":1,"name":"Camille","color":"#7E57C2","isActive":true,"targetNumber":7,"touches":3,"lives":3,"isKiller":true,"isEliminated":false}""",
            json["players"]![0]!.ToJsonString());
    }

    [Fact]
    public void Cricket_sends_targets_and_marks()
    {
        var marks = new Dictionary<int, int> { [20] = 3, [25] = 1 };
        var solo = new ScoreboardUiState
        {
            GameType = GameType.Cricket, CricketPlayers = [new(1, "Camille", "#FF7E57C2", 40, marks)], ActivePlayerId = 1,
        };
        var json = Parse(solo);
        Assert.Equal("[20,19,18,17,16,15,25]", json["cricketTargets"]!.ToJsonString());
        Assert.Equal("""{"20":3,"19":0,"18":0,"17":0,"16":0,"15":0,"25":1}""", json["players"]![0]!["marks"]!.ToJsonString());
        Assert.Equal(40, (int)json["players"]![0]!["score"]!);

        var duo = Parse(new ScoreboardUiState
        {
            GameType = GameType.CricketTeam,
            CricketPlayers = [new(1, "Camille", "", 40, marks), new(3, "Hugo", ""), new(2, "Jules", "", 40, marks), new(4, "Zoé", "")],
            ActivePlayerId = 3,
            TeamByPlayerId = Teams,
        });
        Assert.Equal([40, 0], duo["players"]!.AsArray().Select(p => (int)p!["score"]!));
        Assert.Equal(3, (int)duo["players"]![0]!["marks"]!["20"]!);
    }

    [Fact]
    public void Events_say_who_and_only_a_victory_says_more()
    {
        var state = new ScoreboardUiState();
        Assert.Equal(
            """{"player":"Équipe 2","kind":"victory","subtitle":"Jules + Zoé","isKing":true}""",
            Event(new CastEvent.Victory("Équipe 2", "Jules + Zoé", true)));
        Assert.Equal("""{"player":"Zoé","kind":"becameKiller"}""", Event(new CastEvent.BecameKiller("Zoé")));
        Assert.Equal("""{"player":"Zoé","kind":"eliminated"}""", Event(new CastEvent.Eliminated("Zoé")));
        Assert.False(Parse(state).ContainsKey("event"));

        string Event(CastEvent gameEvent)
        {
            var json = CastPayload.State(state, gameEvent);
            return json[(json.IndexOf("\"event\":", StringComparison.Ordinal) + 8)..^1];
        }
    }

    [Fact]
    public void Reset_is_the_documented_message() => Assert.Equal("""{"type":"reset"}""", CastPayload.Reset);
}
