using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data;

/// <summary>Filtre de purge de la base, piloté depuis les paramètres.</summary>
public sealed record PurgeFilter
{
    /// <summary>Les modes visés. Vide = tous les jeux.</summary>
    public IReadOnlySet<GameType> GameTypes { get; init; } = new HashSet<GameType>();
    public long? From { get; init; }
    public long? To { get; init; }
    public bool OnlyCompleted { get; init; }

    internal IReadOnlyList<string> GameTypeNames =>
        GameTypes.Count == 0 ? [""] : GameTypes.Select(type => type.StorageName()).ToList();

    internal int AllGameTypes => GameTypes.Count == 0 ? 1 : 0;
    internal int OnlyCompletedFlag => OnlyCompleted ? 1 : 0;
}

/// <summary>Bilan Killer d'un joueur sur une partie, figé à sa clôture.</summary>
public sealed record KillerOutcome(int Eliminations, bool WasEliminated);

/// <summary>Ce que la purge va supprimer, affiché à l'utilisateur avant confirmation.</summary>
public sealed record PurgePreview(int Matches, int Throws, int Players);
