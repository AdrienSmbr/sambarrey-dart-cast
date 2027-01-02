namespace SambarreyDart.Presentation.Common;

/// <summary>Petits accords et énumérations communs aux écrans de statistiques.</summary>
public static class FrenchText
{
    /// <summary>« 0 partie », « 1 partie », « 2 parties ».</summary>
    public static string Count(long count, string singular, string plural) => $"{count} {(count < 2 ? singular : plural)}";

    /// <summary>« 1er », « 2e », « 3e ».</summary>
    public static string Ordinal(int rank) => rank == 1 ? "1er" : $"{rank}e";

    /// <summary>« Léa », « Léa et Hugo », « Léa, Hugo et Zoé ».</summary>
    public static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} et {names[^1]}",
    };
}
