using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Presentation.Players;

namespace SambarreyDart.Ui.Players;

internal static class PlayersServices
{
    public static void AddPlayers(this IServiceCollection services)
    {
        services.AddSingleton<PlayersViewModel>();
    }
}
