using SambarreyDart.Cloud.Leaderboard;

namespace SambarreyDart.Cloud.Tests.Leaderboard;

public class LeaderboardTotalsTests
{
    private static IReadOnlyDictionary<string, object?> Player(object? gamesPlayed) =>
        new Dictionary<string, object?> { ["name"] = "Capucine", ["gamesPlayed"] = gamesPlayed };

    [Fact]
    public void Le_total_additionne_les_parties_de_tous_les_joueurs()
    {
        Assert.Equal(22, LeaderboardTotals.GamesPlayed([Player(12), Player(9L), Player(1)]));
    }

    [Fact]
    public void Un_classement_vide_vaut_zero()
    {
        Assert.Equal(0, LeaderboardTotals.GamesPlayed([]));
    }

    [Fact]
    public void Une_fiche_sans_gamesPlayed_ou_non_numerique_compte_pour_zero()
    {
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players =
        [
            new Dictionary<string, object?> { ["name"] = "Sans parties" },
            Player(null),
            Player("douze"),
            Player(double.NaN),
            Player(4),
        ];

        Assert.Equal(4, LeaderboardTotals.GamesPlayed(players));
    }

    [Fact]
    public void Des_parties_portees_en_double_sont_comptees()
    {
        Assert.Equal(7, LeaderboardTotals.GamesPlayed([Player(3.0), Player(4.0f)]));
    }
}
