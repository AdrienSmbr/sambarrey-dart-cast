namespace SambarreyDart.Domain.Game;

/// <summary>État d'un joueur dans une partie de Killer (classique ou compétitif).</summary>
/// <param name="TargetNumber">Chiffre attribué (ex. 1 à 20).</param>
/// <param name="Touches">Nombre de barres au Killer classique (3 = devenir Killer) ; nombre de vies en compétitif.</param>
public sealed record KillerPlayerState(
    long PlayerId,
    string Name,
    string AvatarColorHex,
    int TargetNumber,
    int Touches = 0,
    bool IsKiller = false,
    bool IsEliminated = false);
