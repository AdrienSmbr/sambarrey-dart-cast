using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Game;

/// <summary>Identité d'un joueur inscrit à la partie, dans son ordre de passage.</summary>
public sealed record ReplayPlayer(
    long PlayerId,
    string Name,
    string AvatarColorHex,
    int KillerTargetNumber = 0);

/// <summary>Un lancer tel qu'il est stocké : seules ces trois infos pilotent la partie.</summary>
public sealed record ReplayThrow(long PlayerId, int BaseValue, int Multiplier);

public sealed record ReplayConfig(GameType GameType, int StartingScore, bool DoubleOut);

/// <summary>Issue d'une fléchette au X01 (voir <see cref="GameReplay.EvaluateX01Throw"/>).</summary>
public sealed record X01Outcome(int NewScore, bool IsBust, bool IsWinner, string? BustMessage);
