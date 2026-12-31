using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SambarreyDart.Presentation.Leaderboard;

namespace SambarreyDart.Ui.Leaderboard;

internal static class LeaderboardServices
{
    public static void AddLeaderboard(this IServiceCollection services)
    {
        services.TryAddSingleton<ArchivedLeaderboard>();
        services.AddSingleton<LeaderboardViewModel>();
    }
}
