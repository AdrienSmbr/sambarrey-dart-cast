namespace SambarreyDart.Presentation.Settings;

/// <summary>
/// Stockage clé/valeur persistant, vu depuis la couche présentation. L'app le branche sur les
/// préférences de l'appareil ; les tests utilisent <see cref="InMemoryKeyValueStore"/>.
/// </summary>
public interface IKeyValueStore
{
    bool ContainsKey(string key);

    string? GetString(string key, string? defaultValue = null);

    /// <summary>Écrit la valeur ; <c>null</c> efface la clé.</summary>
    void SetString(string key, string? value);

    bool GetBool(string key, bool defaultValue);

    void SetBool(string key, bool value);

    int GetInt(string key, int defaultValue);

    void SetInt(string key, int value);

    double GetDouble(string key, double defaultValue);

    void SetDouble(string key, double value);

    void Remove(string key);
}
