using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Presentation.Leaderboard;

namespace SambarreyDart.Ui.Leaderboard;

internal static class LeaderboardServices
{
    public static void AddLeaderboard(this IServiceCollection services)
    {
        services.TryAddSingleton<ArchivedLeaderboard>();
        services.AddSingleton(provider => new LeaderboardViewModel(
            provider.GetRequiredService<DartRepository>(),
            provider.GetRequiredService<ArchivedLeaderboard>(),
            provider.GetRequiredService<ILeaderboardPublisher>));
    }
}
