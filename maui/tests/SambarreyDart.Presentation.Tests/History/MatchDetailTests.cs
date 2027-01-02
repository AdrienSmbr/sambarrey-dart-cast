using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.History;

namespace SambarreyDart.Presentation.Tests.History;

public class MatchDetailTests
{
    private static readonly PlayerEntity[] Players =
    [
        new() { Id = 1, Name = "Léa", AvatarColorHex = "#FFE91E63" },
        new() { Id = 2, Name = "Hugo", AvatarColorHex = "#FF00B0FF" },
        new() { Id = 3, Name = "Zoé", AvatarColorHex = "#FF43A047" },
        new() { Id = 4, Name = "Oscar", AvatarColorHex = "#FFFF7043" },
    ];

    private long _nextThrowId = 1;

    [Fact]
    public void Un_301_montre_places_moyennes_et_volees()
    {
        var match = Finished(GameType.X01_301, 100, winner: 2);
        MatchPlayerEntity[] entries = [Entry(1, 1, rank: 2), Entry(2, 2, rank: 1, isWinner: true)];
        ThrowEntity[] throws =
        [
            .. Turn(1, 1, (20, 3), (0, 1), (25, 2)),
            .. Turn(2, 1, (20, 3), (20, 1), (5, 1)),
            .. Turn(1, 2, (1, 1), (1, 1), (1, 1)),
            .. Turn(2, 2, (5, 1), (5, 2)),
        ];

        var detail = MatchDetail.Build(match, entries, Players, throws);

        Assert.Equal("11 fléchettes  •  4 volées", detail.Summary);
        Assert.Equal([("1er", "Hugo", true), ("2e", "Léa", false)], detail.Ranking.Select(line => (line.Rank, line.Name, line.IsWinner)));
        Assert.Equal(["Hugo", "Léa"], detail.Stats.Select(card => card.Name));
        Assert.Equal("20,0 pts", Value(detail.Stats[0], "Moyenne / Fléchette (PPD)"));
        Assert.Equal("60,0 pts", Value(detail.Stats[0], "Moyenne / Volée (PPR)"));
        Assert.Equal("1 (16,7%)", Value(detail.Stats[1], "Ratés (0)"));

        Assert.Equal(["T20", "0", "BULL"], detail.Turns[0].Darts.Select(dart => dart.Label));
        Assert.True(detail.Turns[0].IsBig);
        Assert.Equal(("+85 pts", "Restant : 15"), (detail.Turns[1].Score, detail.Turns[1].Remaining));
        Assert.Equal((DartKind.Empty, "Gagné !"), (detail.Turns[3].Darts[2].Kind, detail.Turns[3].Remaining));
    }

    [Fact]
    public void Une_volee_bustee_ne_retire_rien()
    {
        var bust = Turn(1, 1, (20, 1), (20, 3)).Select(dart => dart with { IsBust = true }).ToArray();

        var detail = MatchDetail.Build(Running(GameType.X01_301, 50), [Entry(1, 1), Entry(2, 2)], Players, bust);

        var turn = Assert.Single(detail.Turns);
        Assert.Equal(("BUST", "Restant : 50", true), (turn.Score, turn.Remaining, turn.IsBust));
        Assert.Equal(StatTone.Error, detail.Stats[0].Lines.Single(line => line.Label == "Busts").Tone);
    }

    [Fact]
    public void En_duo_le_reste_est_celui_de_l_equipe_et_les_deux_coequipiers_gagnent()
    {
        var match = Finished(GameType.X01Team, 100, winner: 3);
        MatchPlayerEntity[] entries =
        [
            Entry(1, 1, rank: 1, isWinner: true, team: 1), Entry(2, 2, rank: 2, team: 2),
            Entry(3, 3, rank: 1, isWinner: true, team: 1), Entry(4, 4, rank: 2, team: 2),
        ];
        ThrowEntity[] throws = [.. Turn(1, 1, (20, 3)), .. Turn(2, 1, (10, 1)), .. Turn(3, 1, (20, 2))];

        var detail = MatchDetail.Build(match, entries, Players, throws);

        Assert.Equal(["Restant : 40", "Restant : 90", "Gagné !"], detail.Turns.Select(turn => turn.Remaining));
        Assert.Equal(["1er Léa Équipe 1", "1er Zoé Équipe 1", "2e Hugo Équipe 2", "2e Oscar Équipe 2"],
            detail.Ranking.Select(line => $"{line.Rank} {line.Name} {line.Team}"));
        Assert.Equal([true, true, false], detail.Stats.Select(card => card.IsWinner));
    }

    [Fact]
    public void Une_partie_en_cours_n_a_pas_de_classement() =>
        Assert.Empty(MatchDetail.Build(Running(GameType.Cricket, 0), [Entry(1, 1), Entry(2, 2)], Players, []).Ranking);

    [Fact]
    public void Une_partie_ancienne_sans_places_met_quand_meme_le_vainqueur_en_tete()
    {
        var detail = MatchDetail.Build(
            Finished(GameType.Cricket, 0, winner: 2), [Entry(1, 1), Entry(2, 2, isWinner: true)], Players, []);

        Assert.Equal([("1er", "Hugo"), ("–", "Léa")], detail.Ranking.Select(line => (line.Rank, line.Name)));
    }

    [Fact]
    public void Au_killer_seuls_les_chiffres_attribues_comptent()
    {
        MatchPlayerEntity[] entries =
            [Entry(1, 1) with { KillerTargetNumber = 7 }, Entry(2, 2) with { KillerTargetNumber = 9 }];

        var detail = MatchDetail.Build(Running(GameType.Killer, 0), entries, Players, Turn(1, 1, (7, 1), (9, 2), (20, 3)));

        var card = Assert.Single(detail.Stats);
        Assert.Equal("2", Value(card, "Chiffres touchés"));
        Assert.DoesNotContain(card.Lines, line => line.Label == "Score total marqué");
    }

    private static string Value(PlayerStatCard card, string label) => card.Lines.Single(line => line.Label == label).Value;

    private static MatchEntity Running(GameType type, int score) => new() { Id = 1, GameType = type, StartingScore = score };

    private static MatchEntity Finished(GameType type, int score, long winner) =>
        Running(type, score) with { Status = MatchStatus.Completed, WinnerPlayerId = winner };

    private static MatchPlayerEntity Entry(long id, int order, int rank = 0, bool isWinner = false, int team = 0) =>
        new() { MatchId = 1, PlayerId = id, OrderPosition = order, FinalRank = rank, IsWinner = isWinner, TeamNumber = team };

    private ThrowEntity[] Turn(long player, int turn, params (int Value, int Multiplier)[] darts) =>
        darts.Select((dart, index) => new ThrowEntity
        {
            Id = _nextThrowId++, MatchId = 1, PlayerId = player, TurnIndex = turn, DartIndex = index + 1,
            BaseValue = dart.Value, Multiplier = dart.Multiplier,
        }).ToArray();
}
