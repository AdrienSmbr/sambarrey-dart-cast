namespace SambarreyDart.Presentation.Input;

/// <summary>
/// Textes et règles du pavé de saisie unique, partagé par le 301/501, le Cricket et le Killer.
/// La disposition est strictement identique dans les trois jeux.
/// </summary>
public static class NumpadLabel
{
    /// <summary>Une volée, partout dans l'app : trois fléchettes puis on passe la main.</summary>
    public const int DartsPerTurn = 3;

    /// <summary>
    /// Disposition figée du pavé : 20 vers 1, quatre rangées de cinq, le plus fréquent en haut.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> Rows { get; } =
    [
        [20, 19, 18, 17, 16],
        [15, 14, 13, 12, 11],
        [10, 9, 8, 7, 6],
        [5, 4, 3, 2, 1],
    ];

    /// <summary>
    /// Libellé court du multiplicateur (×1/×2/×3) : « SIMPLE/DOUBLE/TRIPLE » en toutes lettres
    /// prenait une place disproportionnée pour une info que le joueur n'a pas besoin de lire,
    /// seulement de reconnaître d'un coup d'oeil.
    /// </summary>
    public static string MultiplierLabel(int multiplier) => $"×{multiplier}";

    /// <summary>Le triple n'existe pas au bull : on retombe sur le double bull.</summary>
    public static int BullMultiplier(int selectedMultiplier) => selectedMultiplier > 2 ? 2 : selectedMultiplier;

    /// <summary>Sur un écran étroit les libellés rétrécissent avec la touche, sinon « BULL (25) » se fait tronquer.</summary>
    public static string BullLabel(bool compact) => compact ? "BULL" : "BULL (25)";

    public static string MissLabel(bool compact) => compact ? "RATÉ" : "RATÉ (0)";

    public static string UndoLabel(bool compact) => compact ? "Annuler" : "Annuler le dernier lancer";

    /// <summary>
    /// Libellé du bouton qui solde la volée en ratés.
    ///
    /// « Merde » est réservé à la volée entière : c'est le mot de la table quand les
    /// trois fléchettes sont à jeter, et il reste au singulier. « 3 merde » est
    /// l'expression telle qu'elle se dit ici, pas un dénombrement. Sur une volée
    /// déjà entamée il ne reste qu'un ou deux ratés à saisir, et « raté » dit
    /// exactement ça : c'est d'ailleurs le mot du bouton d'à côté.
    ///
    /// Le libellé annonce combien de fléchettes le bouton va réellement passer : figé à « 3 »,
    /// il promettait trois ratés même quand il n'en restait qu'un à saisir.
    /// </summary>
    /// <param name="dartsRemaining">Fléchettes qu'il reste à saisir dans la volée en cours, entre 1 et 3.</param>
    public static string TripleMissLabel(int dartsRemaining) =>
        Math.Clamp(dartsRemaining, 1, DartsPerTurn) switch
        {
            DartsPerTurn => $"{DartsPerTurn} MERDE",
            2 => "2 RATÉS",
            _ => "1 RATÉ",
        };
}
