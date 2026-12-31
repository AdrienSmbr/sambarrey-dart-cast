using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Presentation.History;

namespace SambarreyDart.Ui.History;

internal static class HistoryServices
{
    public static void AddHistory(this IServiceCollection services) => services.AddSingleton<HistoryViewModel>();
}
