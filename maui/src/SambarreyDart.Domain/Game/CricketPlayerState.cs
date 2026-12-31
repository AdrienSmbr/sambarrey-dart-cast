namespace SambarreyDart.Domain.Game;

/// <summary>État d'un joueur (ou d'une équipe, en duo) dans une partie de Cricket.</summary>
public sealed record CricketPlayerState
{
    public CricketPlayerState(
        long playerId,
        string name,
        string avatarColorHex,
        int score = 0,
        IReadOnlyDictionary<int, int>? marks = null)
    {
        PlayerId = playerId;
        Name = name;
        AvatarColorHex = avatarColorHex;
        Score = score;
        Marks = marks ?? NewEmptyMarks();
    }

    public long PlayerId { get; init; }
    public string Name { get; init; }
    public string AvatarColorHex { get; init; }
    public int Score { get; init; }

    /// <summary>Marques par chiffre (20, 19, 18, 17, 16, 15 et 25), de 0 à 3. Trois marques ferment le chiffre.</summary>
    public IReadOnlyDictionary<int, int> Marks { get; init; }

    public bool IsNumberClosed(int number) => MarksOf(number) >= 3;

    public bool IsAllClosed()
    {
        foreach (var target in CricketEngine.TargetNumbers)
        {
            if (!IsNumberClosed(target)) return false;
        }
        return true;
    }

    /// <summary>Marques posées sur <paramref name="number"/> ; 0 pour un chiffre hors Cricket.</summary>
    public int MarksOf(int number) => Marks.TryGetValue(number, out var marks) ? marks : 0;

    public bool Equals(CricketPlayerState? other) =>
        other is not null
        && PlayerId == other.PlayerId
        && Name == other.Name
        && AvatarColorHex == other.AvatarColorHex
        && Score == other.Score
        && StructuralEquality.DictionaryEqual(Marks, other.Marks);

    public override int GetHashCode() =>
        HashCode.Combine(PlayerId, Name, AvatarColorHex, Score, StructuralEquality.DictionaryHash(Marks));

    private static Dictionary<int, int> NewEmptyMarks()
    {
        var marks = new Dictionary<int, int>(CricketEngine.TargetNumbers.Count);
        foreach (var target in CricketEngine.TargetNumbers) marks[target] = 0;
        return marks;
    }
}
