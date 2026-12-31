using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Tests.Leaderboard;

public sealed class ArchivedLeaderboardTests
{
    private static readonly DateTimeOffset Date = new(2026, 9, 5, 20, 0, 0, TimeSpan.Zero);

    private static RemoteLeaderboard Remote() => new(Date,
    [
        new Dictionary<string, object?>
        {
            ["name"] = "Zoé", ["avatarColorHex"] = "#E91E63", ["totalWins"] = 12L, ["gamesPlayed"] = 40L,
            ["secondPlaces"] = 7L, ["thirdPlaces"] = 3L, ["podiumPoints"] = 53L, ["x01PPR"] = 41.25,
        },
        new Dictionary<string, object?> { ["name"] = "Hugo", ["totalWins"] = 2.0, ["x01PPR"] = 0.0 },
        new Dictionary<string, object?> { ["totalWins"] = 9L },
    ]);

    [Fact]
    public void La_copie_survit_a_un_redemarrage()
    {
        var store = new InMemoryKeyValueStore();
        new ArchivedLeaderboard(store).Store(Remote());

        var reread = new ArchivedLeaderboard(store);
        Assert.True(reread.IsVisible);
        Assert.Equal(Date, reread.UpdatedAt);
        Assert.Equal(
            [new ArchivedPlayer("Zoé", "#E91E63", 12, 40, 7, 3, 53, 41.25), new ArchivedPlayer("Hugo", "", 2, 0, 0, 0, 0, null)],
            reread.Players);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(39, true)]
    [InlineData(40, false)]
    public void Seul_un_import_qui_couvre_l_ancien_total_la_remplace(long localGames, bool visible)
    {
        var archive = new ArchivedLeaderboard(new InMemoryKeyValueStore());
        archive.Store(Remote());

        archive.OnMatchesImported(localGames);

        Assert.Equal(visible, archive.IsVisible);
    }

    [Fact]
    public void L_import_de_vraies_parties_la_masque_pour_de_bon()
    {
        var store = new InMemoryKeyValueStore();
        var archive = new ArchivedLeaderboard(store);
        var changes = 0;
        archive.Changed += () => changes++;

        archive.Store(Remote());
        archive.MarkSuperseded();
        archive.MarkSuperseded();

        Assert.Equal(2, changes);
        Assert.False(archive.IsVisible);
        Assert.False(new ArchivedLeaderboard(store).IsVisible);
    }

    [Theory]
    [InlineData("pas du json")]
    [InlineData("{}")]
    [InlineData("""{"players":[{"name":3}]}""")]
    public void Une_copie_abimee_vaut_une_copie_vide(string json)
    {
        var store = new InMemoryKeyValueStore();
        store.SetString("archived_leaderboard", json);
        var archive = new ArchivedLeaderboard(store);
        Assert.Empty(archive.Players);
        Assert.False(archive.IsVisible);
    }
}
