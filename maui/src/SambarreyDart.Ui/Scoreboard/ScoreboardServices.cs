using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Presentation.Scoreboard;

namespace SambarreyDart.Ui.Scoreboard;

internal static class ScoreboardServices
{
    public static void AddScoreboard(this IServiceCollection services)
    {
        services.AddTransient<ScoreboardViewModel>();
        services.AddSingleton<ICastScoreboard, NoCastScoreboard>();
    }
}
