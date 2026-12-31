namespace SambarreyDart.Presentation.Settings;

/// <summary>
/// Stockage en mémoire, pour les tests et les aperçus. Une valeur relue sous un autre type que
/// celui de son écriture rend la valeur par défaut, comme le ferait un fichier de préférences abîmé.
/// </summary>
public sealed class InMemoryKeyValueStore : IKeyValueStore
{
    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public bool ContainsKey(string key)
    {
        lock (_gate)
        {
            return _values.ContainsKey(key);
        }
    }

    public string? GetString(string key, string? defaultValue = null) => Get(key, defaultValue);

    public void SetString(string key, string? value)
    {
        if (value is null)
        {
            Remove(key);
        }
        else
        {
            Set(key, value);
        }
    }

    public bool GetBool(string key, bool defaultValue) => Get(key, defaultValue);

    public void SetBool(string key, bool value) => Set(key, value);

    public int GetInt(string key, int defaultValue) => Get(key, defaultValue);

    public void SetInt(string key, int value) => Set(key, value);

    public double GetDouble(string key, double defaultValue) => Get(key, defaultValue);

    public void SetDouble(string key, double value) => Set(key, value);

    public void Remove(string key)
    {
        lock (_gate)
        {
            _values.Remove(key);
        }
    }

    private T Get<T>(string key, T defaultValue)
    {
        lock (_gate)
        {
            return _values.TryGetValue(key, out var stored) && stored is T typed ? typed : defaultValue;
        }
    }

    private void Set(string key, object value)
    {
        lock (_gate)
        {
            _values[key] = value;
        }
    }
}
