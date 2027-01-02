using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Presentation.Settings;

/// <summary>Ce que la purge doit effacer.</summary>
public enum PurgeScope
{
    ThrowsOnly,
    Matches,
    Everything,
}

public static class PurgeScopeExtensions
{
    public static IReadOnlyList<PurgeScope> All { get; } = [PurgeScope.ThrowsOnly, PurgeScope.Matches, PurgeScope.Everything];

    public static string Label(this PurgeScope scope) => scope switch
    {
        PurgeScope.ThrowsOnly => "Lancers seulement",
        PurgeScope.Matches => "Parties et lancers",
        PurgeScope.Everything => "Tout, joueurs compris",
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };

    public static string Description(this PurgeScope scope) => scope switch
    {
        PurgeScope.ThrowsOnly => "Vide les lancers mais conserve les parties et leur composition.",
        PurgeScope.Matches => "Supprime les parties sélectionnées ainsi que tous leurs lancers.",
        PurgeScope.Everything => "Remise à zéro complète : parties, lancers et fiches joueurs.",
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };
}

/// <summary>Les choix de la purge, tels que cochés à l'écran.</summary>
public sealed record PurgeOptions
{
    public const int RecentDays = 30;

    private const long DayMs = 24L * 60 * 60 * 1000;

    public PurgeScope Scope { get; init; } = PurgeScope.Matches;

    /// <summary>Les jeux visés. Aucun = tous.</summary>
    public IReadOnlySet<GameType> GameTypes { get; init; } = new HashSet<GameType>();

    public bool OnlyRecent { get; init; }
    public bool OnlyCompleted { get; init; }

    /// <summary>
    /// Une remise à zéro ne se filtre pas : effacer tous les joueurs en gardant certaines parties
    /// laisserait des parties sans personne.
    /// </summary>
    public bool CanFilter => Scope != PurgeScope.Everything;

    public PurgeOptions Toggle(GameType type)
    {
        var types = new HashSet<GameType>(GameTypes);
        if (!types.Add(type)) types.Remove(type);
        return this with { GameTypes = types };
    }

    public PurgeFilter ToFilter(long nowMs) => CanFilter
        ? new PurgeFilter
        {
            GameTypes = GameTypes,
            From = OnlyRecent ? nowMs - RecentDays * DayMs : null,
            OnlyCompleted = OnlyCompleted,
        }
        : new PurgeFilter();
}
