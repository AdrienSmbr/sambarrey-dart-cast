using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Presentation.DevLab;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Ui.Settings;

internal static class SettingsServices
{
    public static void AddSettings(this IServiceCollection services)
    {
        services.AddSingleton(provider => new SettingsViewModel(
            provider.GetRequiredService<DartRepository>(),
            provider.GetRequiredService<DatabaseTransfer>(),
            provider.GetRequiredService<ILeaderboardPublisher>(),
            provider.GetRequiredService<IDialogService>()));
        services.AddSingleton<DevLabViewModel>();
    }
}
