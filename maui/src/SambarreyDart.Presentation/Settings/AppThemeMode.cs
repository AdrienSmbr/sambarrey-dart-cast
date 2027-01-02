namespace SambarreyDart.Presentation.Settings;

/// <summary>Thème de l'application : celui du système, ou forcé clair / sombre.</summary>
public enum AppThemeMode
{
    System,
    Light,
    Dark,
}

public static class AppThemeModeExtensions
{
    /// <summary>Nom enregistré dans les préférences (celui de l'ancienne app).</summary>
    public static string StorageName(this AppThemeMode mode) => mode switch
    {
        AppThemeMode.Light => "LIGHT",
        AppThemeMode.Dark => "DARK",
        _ => "SYSTEM",
    };

    /// <summary>Une valeur absente ou inconnue retombe sur le thème du système.</summary>
    public static AppThemeMode ParseAppThemeMode(string? stored) => stored switch
    {
        "LIGHT" => AppThemeMode.Light,
        "DARK" => AppThemeMode.Dark,
        _ => AppThemeMode.System,
    };
}
