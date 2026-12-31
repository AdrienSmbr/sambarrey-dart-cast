using Android.Content;
using Android.Net.Wifi;
using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.App.Services;

/// <summary>Laisse passer les réponses des Chromecast le temps d'une recherche.</summary>
internal sealed class WifiMulticastLock : IMulticastLock
{
    public IDisposable Acquire()
    {
        var wifi = Android.App.Application.Context.GetSystemService(Context.WifiService) as WifiManager;
        var held = wifi?.CreateMulticastLock("sambarrey-dart");
        held?.SetReferenceCounted(false);
        held?.Acquire();
        return new Release(held);
    }

    private sealed class Release(WifiManager.MulticastLock? held) : IDisposable
    {
        public void Dispose()
        {
            if (held?.IsHeld == true) held.Release();
        }
    }
}
