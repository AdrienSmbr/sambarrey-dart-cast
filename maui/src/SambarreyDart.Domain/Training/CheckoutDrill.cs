namespace SambarreyDart.Domain.Training;

/// <summary>
/// Les finitions proposées à l'entraînement au checkout.
///
/// Bornées à 170 (la finition maximale) et démarrées à 41 : en dessous, une
/// finition se joue en deux fléchettes et n'apprend rien sur la construction du
/// score. Ce sont les scores qu'on rencontre réellement en fin de partie.
/// </summary>
public static class CheckoutDrill
{
    public const int MinCheckout = 41;
    public const int MaxCheckout = 170;

    /// <summary>Scores sans aucune finition en trois fléchettes.</summary>
    private static readonly HashSet<int> ImpossibleCheckouts = [169, 168, 166, 165, 163, 162, 159];

    /// <summary>
    /// Les finitions praticables, du plus simple au plus dur.
    ///
    /// Les scores sans finition en trois fléchettes sont écartés : les proposer ferait
    /// échouer le joueur sur une cible qui n'existe pas, ce qui n'entraîne rien.
    /// </summary>
    public static IReadOnlyList<int> Checkouts { get; } =
        Enumerable.Range(MinCheckout, MaxCheckout - MinCheckout + 1)
            .Where(score => !ImpossibleCheckouts.Contains(score))
            .ToList();
}
