using static SambarreyDart.Data.SqliteExtensions;

namespace SambarreyDart.Data;

/// <summary>Lectures propres à l'écran « Nouvelle partie ».</summary>
public sealed partial class DartRepository
{
    /// <summary>Dernier tour joué de chaque partie, sans charger ses lancers. Une partie sans lancer est absente.</summary>
    public Task<IReadOnlyDictionary<long, int>> GetLastTurnByMatchAsync(IReadOnlyList<long> matchIds)
    {
        if (matchIds.Count == 0) return Task.FromResult<IReadOnlyDictionary<long, int>>(new Dictionary<long, int>());

        return ReadAsync<IReadOnlyDictionary<long, int>>(connection =>
        {
            var parameters = new List<SqlParameter>(matchIds.Count);
            var placeholders = ExpandList(":matchIds", matchIds, parameters);
            return connection
                .Query<(long MatchId, int Turn)>(
                    $"SELECT matchId, MAX(turnIndex) FROM throws WHERE matchId IN ({placeholders}) GROUP BY matchId",
                    _ => row => (row.GetInt64(0), row.GetInt32(1)),
                    parameters.ToArray())
                .ToDictionary(entry => entry.MatchId, entry => entry.Turn);
        });
    }
}
