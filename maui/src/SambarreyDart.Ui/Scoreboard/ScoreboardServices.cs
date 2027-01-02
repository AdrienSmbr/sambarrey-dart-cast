using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Ui.Scoreboard;

internal static class ScoreboardServices
{
    public static void AddScoreboard(this IServiceCollection services)
    {
        services.AddSingleton<ScoreboardWriteQueue>();
        services.AddTransient<ScoreboardViewModel>();

        // Client et recherche ne sont créés qu'à la première utilisation de la télé, jamais au démarrage.
        services.AddSingleton<ICastScoreboard>(provider => new CastScoreboard(
            provider.GetRequiredService<ICastClient>,
            provider.GetRequiredService<ICastDeviceDiscovery>,
            provider.GetRequiredService<IAppPreferences>()));
    }
}
