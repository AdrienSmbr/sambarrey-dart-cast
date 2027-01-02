using Microsoft.Extensions.Logging;
using SambarreyDart.App.Services;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Data;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Ui;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        Diagnostics.Start();

        // La base s'ouvre pendant que la vue web démarre : elle est prête quand l'accueil la demande.
        var path = Path.Combine(FileSystem.AppDataDirectory, DartDatabase.DatabaseName);
        var database = Task.Run(() => DartDatabase.Open(path));

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Logging.AddProvider(new JournalLogger());
        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddSambarreyUi(() => database.GetAwaiter().GetResult());

        builder.Services.AddSingleton<IKeyValueStore, DeviceKeyValueStore>();
        builder.Services.AddSingleton<ITokenStore, DeviceTokenStore>();
        builder.Services.AddSingleton<IDeviceInfoProvider, ScreenInfo>();
        builder.Services.AddSingleton<IFileExchange, DeviceFileExchange>();
        builder.Services.AddSingleton<ISoundPlayer, DeviceSoundPlayer>();
        builder.Services.AddSingleton<ISpeechSynthesizer, DeviceSpeech>();
#if ANDROID
        builder.Services.AddSingleton<IMulticastLock, WifiMulticastLock>();
#endif

        var app = builder.Build();
        Diagnostics.Mark("app construite");
        return app;
    }
}
