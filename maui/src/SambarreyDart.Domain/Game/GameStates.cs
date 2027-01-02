namespace SambarreyDart.Domain.Game;

/// <summary>État d'un joueur dans une partie X01 (301 / 501 / 701).</summary>
public sealed record PlayerGameState(
    long PlayerId,
    string Name,
    string AvatarColorHex,
    int RemainingScore,
    int ScoreAtTurnStart,
    int LegsWon = 0)
{
    public PlayerGameState(long playerId, string name, string avatarColorHex, int remainingScore)
        : this(playerId, name, avatarColorHex, remainingScore, remainingScore)
    {
    }
}

/// <summary>Une fléchette telle qu'affichée dans la volée en cours.</summary>
public sealed record DartThrowDisplay(int BaseValue, int Multiplier)
{
    public int Points => BaseValue * Multiplier;

    public string Text =>
        BaseValue == 0 ? "0"
        : Multiplier == 2 ? $"D{BaseValue}"
        : Multiplier == 3 ? $"T{BaseValue}"
        : $"{BaseValue}";

    /// <summary>Libellé parlé, ex. « Triple 19 », utilisé par l'annonceur vocal.</summary>
    public string SpokenText =>
        BaseValue == 0 ? "raté"
        : BaseValue == 25 && Multiplier == 2 ? "double bull"
        : BaseValue == 25 ? "bull"
        : Multiplier == 2 ? $"double {BaseValue}"
        : Multiplier == 3 ? $"triple {BaseValue}"
        : $"{BaseValue}";
}
