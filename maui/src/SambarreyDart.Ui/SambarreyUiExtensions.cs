using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Ui.History;
using SambarreyDart.Ui.Leaderboard;
using SambarreyDart.Ui.Players;
using SambarreyDart.Ui.Scoreboard;
using SambarreyDart.Ui.Services;
using SambarreyDart.Ui.Settings;
using SambarreyDart.Ui.Setup;
using SambarreyDart.Ui.Training;

namespace SambarreyDart.Ui;

public static class SambarreyUiExtensions
{
    /// <summary>
    /// Enregistre tout ce qui est commun à l'app et à l'hôte de développement.
    ///
    /// L'hôte fournit ce qui dépend de l'appareil : <see cref="IKeyValueStore"/>, <see cref="ISoundPlayer"/>,
    /// <see cref="ISpeechSynthesizer"/>, <see cref="IFileExchange"/>, <see cref="ITokenStore"/>,
    /// <c>IDeviceInfoProvider</c>, et <see cref="IMulticastLock"/> sur Android.
    /// </summary>
    public static IServiceCollection AddSambarreyUi(this IServiceCollection services, Func<DartDatabase> openDatabase)
    {
        services.AddSingleton(_ => openDatabase());
        services.AddSingleton<DartRepository>();
        services.AddSingleton<DatabaseTransfer>();
        services.AddSingleton<IAppPreferences, AppPreferences>();

        services.AddSingleton<Navigator>();
        services.AddSingleton<INavigationService>(provider => provider.GetRequiredService<Navigator>());
        services.AddSingleton<DialogService>();
        services.AddSingleton<IDialogService>(provider => provider.GetRequiredService<DialogService>());
        services.AddSingleton<DeviceContext>();

        services.AddSingleton<IGameAudioController>(provider => new GameAudioController(
            provider.GetRequiredService<ISoundPlayer>(), provider.GetRequiredService<ISpeechSynthesizer>()));
        services.AddSingleton<GameAudioPreferencesBinding>();

        services.AddSingleton<ICastClient>(_ => new CastClient());
        services.AddSingleton<ICastDeviceDiscovery>(provider => new MdnsCastDeviceDiscovery(provider.GetService<IMulticastLock>()));

        services.AddSingleton(_ => new HttpClient());
        services.AddSingleton<ILeaderboardPublisher>(provider =>
        {
            var archive = provider.GetRequiredService<ArchivedLeaderboard>();
            var online = new LeaderboardPublisher(provider.GetRequiredService<HttpClient>(), provider.GetRequiredService<ITokenStore>())
            {
                LastVersion = archive.PublishedVersion,
            };
            return new HouseLeaderboardPublisher(online, archive);
        });

        // Un enregistrement par famille d'écrans, à côté des écrans eux-mêmes.
        services.AddSetup();
        services.AddPlayers();
        services.AddScoreboard();
        services.AddHistory();
        services.AddLeaderboard();
        services.AddTraining();
        services.AddSettings();
        return services;
    }

    /// <summary>
    /// Démarre ce qui vit autant que l'app sans rien afficher : les réglages de son, la télé restée allumée sur
    /// nos scores, et l'archive de l'ancien classement, qui s'efface dès que les vraies parties sont importées.
    /// </summary>
    internal static void StartBackgroundServices(this IServiceProvider services)
    {
        services.GetRequiredService<GameAudioPreferencesBinding>();
        _ = services.GetRequiredService<ICastScoreboard>().RejoinAsync();
        services.GetRequiredService<SettingsViewModel>().MatchesImported += () => _ = CheckArchiveAsync(services);
    }

    private static async Task CheckArchiveAsync(IServiceProvider services)
    {
        var stats = await services.GetRequiredService<DartRepository>().GetLeaderboardAsync().ConfigureAwait(false);
        services.GetRequiredService<ArchivedLeaderboard>().OnMatchesImported(stats.Sum(stat => (long)stat.GamesPlayed));
    }
}
