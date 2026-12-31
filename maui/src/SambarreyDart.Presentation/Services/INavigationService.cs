namespace SambarreyDart.Presentation.Services;

/// <summary>
/// Navigation entre écrans, vue depuis les ViewModels : aucune dépendance à MAUI ici,
/// l'app fournit l'implémentation (Shell).
/// </summary>
public interface INavigationService
{
    /// <summary>Ouvre un écran. <paramref name="route"/> est une constante de <see cref="Routes"/>.</summary>
    Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null);

    /// <summary>Revient à l'écran précédent.</summary>
    Task GoBackAsync();
}

/// <summary>Les écrans de l'app. Les onglets principaux sont des racines, les autres s'empilent.</summary>
public static class Routes
{
    // Onglets
    public const string Setup = "setup";
    public const string Players = "players";
    public const string History = "history";
    public const string Leaderboard = "leaderboard";
    public const string Olympiads = "olympiads";
    public const string Training = "training";
    public const string Settings = "settings";

    // Écrans empilés
    /// <summary>Paramètre : <see cref="Parameters.MatchId"/> (long).</summary>
    public const string Scoreboard = "scoreboard";
    /// <summary>Paramètre : <see cref="Parameters.OlympiadId"/> (long).</summary>
    public const string OlympiadDetail = "olympiad";
    /// <summary>Paramètres : <see cref="Parameters.TrainingKind"/> (TrainingKind) et <see cref="Parameters.PlayerId"/> (long).</summary>
    public const string TrainingSession = "training-session";
    public const string DevLab = "dev-lab";

    public static class Parameters
    {
        public const string MatchId = "matchId";
        public const string OlympiadId = "olympiadId";
        public const string TrainingKind = "trainingKind";
        public const string PlayerId = "playerId";
    }
}
