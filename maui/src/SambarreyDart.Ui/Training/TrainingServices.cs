using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Data;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Training;

namespace SambarreyDart.Ui.Training;

internal static class TrainingServices
{
    public static void AddTraining(this IServiceCollection services)
    {
        services.AddSingleton<TrainingViewModel>();
        // Un exemplaire par séance. Construit à la main : son dernier paramètre ne sert qu'aux tests.
        services.AddTransient(provider => new TrainingSessionViewModel(
            provider.GetRequiredService<DartRepository>(),
            provider.GetRequiredService<INavigationService>(),
            provider.GetRequiredService<IDialogService>()));
    }
}
