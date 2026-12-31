using SambarreyDart.Cloud.Auth;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.App.Services;

/// <summary>Réglages gardés dans les préférences de l'appareil.</summary>
internal sealed class DeviceKeyValueStore : IKeyValueStore
{
    private static IPreferences Store => Preferences.Default;

    public bool ContainsKey(string key) => Store.ContainsKey(key);

    public string? GetString(string key, string? defaultValue = null) => Store.Get(key, defaultValue);

    public void SetString(string key, string? value)
    {
        if (value is null) Store.Remove(key);
        else Store.Set(key, value);
    }

    public bool GetBool(string key, bool defaultValue) => Store.Get(key, defaultValue);

    public void SetBool(string key, bool value) => Store.Set(key, value);

    public int GetInt(string key, int defaultValue) => Store.Get(key, defaultValue);

    public void SetInt(string key, int value) => Store.Set(key, value);

    public double GetDouble(string key, double defaultValue) => Store.Get(key, defaultValue);

    public void SetDouble(string key, double value) => Store.Set(key, value);

    public void Remove(string key) => Store.Remove(key);
}

/// <summary>
/// Jeton de l'utilisateur anonyme du classement. Il n'ouvre aucune donnée personnelle : les préférences
/// suffisent, là où le trousseau iOS demanderait une autorisation de signature de plus.
/// </summary>
internal sealed class DeviceTokenStore : ITokenStore
{
    private const string Key = "firebase_refresh_token";

    public Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default) =>
        Task.FromResult(Preferences.Default.Get<string?>(Key, null));

    public Task SaveRefreshTokenAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (refreshToken is null) Preferences.Default.Remove(Key);
        else Preferences.Default.Set(Key, refreshToken);
        return Task.CompletedTask;
    }
}
