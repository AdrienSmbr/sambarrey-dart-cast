namespace SambarreyDart.Data.Stats;

/// <summary>
/// Combien de fois un joueur a touché un chiffre donné, tous modes confondus.
///
/// Une ligne par joueur et par chiffre : c'est la matière du palmarès des
/// chiffres favoris, que l'agrégat ne peut pas porter. Il n'a qu'une valeur par
/// colonne, or la question posée est « lesquels », pas « lequel ».
/// </summary>
public sealed record PlayerNumberHits(long PlayerId, int BaseValue, int Hits);
