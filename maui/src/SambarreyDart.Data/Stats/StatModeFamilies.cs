namespace SambarreyDart.Data.Stats;

/// <summary>
/// Les familles de modes, écrites une fois.
///
/// La requête du classement filtre sur le mode à une quinzaine d'endroits. Chaque
/// liste y était recopiée à la main, et l'arrivée du Killer duo l'a prouvé : il
/// manquait dans les huit clauses Killer et duo, si bien que ces parties
/// comptaient dans le total général mais dans aucun détail. Un total qui ne
/// correspond plus à la somme de ses lignes, sans rien pour le signaler.
///
/// Constantes interpolées dans le SQL : la chaîne reste une constante de
/// compilation. Ajouter un mode se fait donc ici, et là seulement. Les valeurs
/// sont les noms de <c>GameType</c> tels qu'ils sont stockés en base
/// (voir <c>GameTypeExtensions.StorageName</c>).
///
/// Publiques et non privées : un test vérifie que chaque <c>GameType</c> tombe
/// dans une famille et une seule. C'est le seul garde-fou contre un mode ajouté
/// à l'enum et oublié ici : l'erreur ne casse rien, elle fausse des chiffres.
/// </summary>
public static class StatModeFamilies
{
    public const string X01Types = "'X01_301', 'X01_501', 'X01_TEAM'";
    public const string CricketTypes = "'CRICKET', 'CRICKET_TEAM'";
    public const string KillerTypes = "'KILLER', 'KILLER_COMPETITIVE', 'KILLER_COMPETITIVE_TEAM'";

    /// <summary>Tous les modes qui se jouent en équipes, Killer duo compris.</summary>
    public const string TeamTypes = "'X01_TEAM', 'CRICKET_TEAM', 'KILLER_COMPETITIVE_TEAM'";
}
