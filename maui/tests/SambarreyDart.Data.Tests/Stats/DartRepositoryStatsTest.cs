using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>Les statistiques telles que le reste de l'app les lit : à travers le dépôt, en asynchrone.</summary>
public class DartRepositoryStatsTest : StatsDatabaseTest
{
    [Fact]
    public async Task Le_depot_rend_le_classement_de_la_base()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var matchId = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: laura);
        PlayTurn(matchId, laura, 1, [(20, 3), (20, 3), (20, 3)]);
        var repository = new DartRepository(Db);

        var leaderboard = await repository.GetLeaderboardAsync();

        Assert.Equal(Dao.GetLeaderboardStats(), leaderboard);
        // Sans rang figé, tout le monde est à égalité de podium : le nom départage.
        Assert.Equal(["Adrien", "Laura"], leaderboard.Select(it => it.Name));
        Assert.Equal(1, leaderboard[1].TotalWins);
        Assert.Equal(1, leaderboard[1].X01Turns180);
    }

    [Fact]
    public async Task Le_depot_rend_le_decompte_des_chiffres_touches()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(20, 1), (20, 1), (5, 1)]);
        var repository = new DartRepository(Db);

        var hits = await repository.GetNumberHitsAsync();

        Assert.Equal(Dao.GetNumberHits(), hits);
        Assert.Equal([(20, 2), (5, 1)], hits.Select(it => (it.BaseValue, it.Hits)));
    }

    [Fact]
    public void Les_statistiques_dependent_des_quatre_tables_de_jeu()
    {
        Assert.Equal(
            new HashSet<string> { "players", "matches", "match_players", "throws" },
            DartRepository.StatisticsTables.ToHashSet());
    }
}
