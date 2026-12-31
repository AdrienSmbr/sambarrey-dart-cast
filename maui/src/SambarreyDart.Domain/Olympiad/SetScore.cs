namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// Le score d'une manche d'une rencontre : points de l'équipe A, points de l'équipe B.
/// Remplace le <c>Pair&lt;Int, Int&gt;</c> de l'app Android.
/// </summary>
public readonly record struct SetScore(int A, int B)
{
    /// <summary>Permet d'écrire une manche comme un simple couple : <c>(21, 19)</c>.</summary>
    public static implicit operator SetScore((int A, int B) set) => new(set.A, set.B);
}
