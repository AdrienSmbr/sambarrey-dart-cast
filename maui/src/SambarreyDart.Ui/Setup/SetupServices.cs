using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Presentation.Setup;

namespace SambarreyDart.Ui.Setup;

internal static class SetupServices
{
    public static void AddSetup(this IServiceCollection services)
    {
        services.AddSingleton<ArchivedLeaderboard>();

        // La base et le réseau sont résolus à l'usage : l'accueil s'affiche sans les attendre.
        services.AddSingleton(provider => new FirstLaunch(
            provider.GetRequiredService<ILeaderboardPublisher>,
            provider.GetRequiredService<ArchivedLeaderboard>(),
            provider.GetRequiredService<IKeyValueStore>()));
        services.AddSingleton(provider => new SetupViewModel(
            provider.GetRequiredService<DartRepository>,
            provider.GetRequiredService<INavigationService>(),
            provider.GetRequiredService<IDialogService>(),
            provider.GetRequiredService<ICastScoreboard>(),
            provider.GetRequiredService<IDeviceInfoProvider>(),
            provider.GetRequiredService<FirstLaunch>()));
    }
}
