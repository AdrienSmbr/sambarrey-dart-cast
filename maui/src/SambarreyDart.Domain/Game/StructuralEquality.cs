namespace SambarreyDart.Domain.Game;

/// <summary>
/// Égalité par contenu pour les listes et dictionnaires portés par les états de jeu.
///
/// Les <c>data class</c> de l'ancienne app comparaient leurs listes élément par élément :
/// deux rejeux du même journal étaient égaux. Un record C# compare ses collections par
/// référence, d'où ces aides, utilisées par les records qui exposent des collections.
/// </summary>
internal static class StructuralEquality
{
    public static bool SequenceEqual<T>(IReadOnlyList<T> left, IReadOnlyList<T> right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        var comparer = EqualityComparer<T>.Default;
        for (var i = 0; i < left.Count; i++)
        {
            if (!comparer.Equals(left[i], right[i])) return false;
        }
        return true;
    }

    public static bool DictionaryEqual<TKey, TValue>(
        IReadOnlyDictionary<TKey, TValue> left,
        IReadOnlyDictionary<TKey, TValue> right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        var comparer = EqualityComparer<TValue>.Default;
        foreach (var (key, value) in left)
        {
            if (!right.TryGetValue(key, out var other) || !comparer.Equals(value, other)) return false;
        }
        return true;
    }

    public static int SequenceHash<T>(IReadOnlyList<T> items)
    {
        var hash = new HashCode();
        for (var i = 0; i < items.Count; i++) hash.Add(items[i]);
        return hash.ToHashCode();
    }

    /// <summary>Indépendant de l'ordre de parcours : deux dictionnaires égaux ont le même code.</summary>
    public static int DictionaryHash<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> items)
    {
        var hash = items.Count;
        foreach (var (key, value) in items) hash ^= HashCode.Combine(key, value);
        return hash;
    }
}
