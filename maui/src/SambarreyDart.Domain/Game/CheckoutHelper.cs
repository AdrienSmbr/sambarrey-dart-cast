using System.Collections.Concurrent;

namespace SambarreyDart.Domain.Game;

/// <summary>
/// Calcule la combinaison de fléchettes permettant de finir un X01.
///
/// Remplace l'ancienne table figée qui ne couvrait qu'une quarantaine de scores :
/// la recherche est faite à la volée et tient compte du nombre de fléchettes qu'il
/// reste dans la volée, pour que la suggestion reste juste après chaque lancer.
/// </summary>
public static class CheckoutHelper
{
    /// <summary>Plus haut score finissable en 3 fléchettes (T20 T20 Bull).</summary>
    public const int MaxCheckout = 170;

    /// <summary>Cibles possibles, ordonnées comme un joueur les jouerait pour préparer sa sortie.</summary>
    private static readonly Segment[] SetupTargets = BuildSetupTargets();

    /// <summary>Cibles valides pour la dernière fléchette en Double Out.</summary>
    private static readonly Segment[] FinishTargets = BuildFinishTargets();

    private readonly record struct Segment(int Base, int Multiplier)
    {
        public int Points => Base * Multiplier;

        public string Label =>
            Base == 25 && Multiplier == 2 ? "Bull"
            : Base == 25 ? "25"
            : Multiplier == 3 ? $"T{Base}"
            : Multiplier == 2 ? $"D{Base}"
            : $"{Base}";
    }

    /// <summary>Suggestion de finition, ou null si le score n'est pas finissable.</summary>
    /// <param name="score">Score restant.</param>
    /// <param name="dartsRemaining">Fléchettes restantes dans la volée (1 à 3).</param>
    /// <param name="doubleOut">Impose de terminer sur un double.</param>
    public static string? GetCheckout(int score, int dartsRemaining = 3, bool doubleOut = true)
    {
        if (score is < 2 or > MaxCheckout) return null;
        if (dartsRemaining is < 1 or > 3) return null;

        return Routes.GetOrAdd((score, dartsRemaining, doubleOut), static key =>
        {
            var route = Solve(key.Score, key.Darts, key.DoubleOut);
            return route is null ? null : Describe(route);
        });
    }

    /// <summary>Réponses déjà trouvées : un score infinissable oblige à essayer toutes les combinaisons,
    /// et l'écran repose la même question à chaque affichage.</summary>
    private static readonly ConcurrentDictionary<(int Score, int Darts, bool DoubleOut), string?> Routes = new();

    private static readonly ConcurrentDictionary<(int Score, int Darts, bool DoubleOut, int Max), IReadOnlyList<string>> Options = new();

    /// <summary>
    /// Plusieurs façons de finir, pas une seule : <c>Solve</c> s'arrête à la première
    /// trouvée, ici on rejoue ce même choix pour chaque première fléchette
    /// possible et on garde les suites obtenues, dans l'ordre où un joueur les
    /// envisagerait (triples d'abord).
    /// </summary>
    /// <param name="score">Score restant.</param>
    /// <param name="dartsRemaining">Fléchettes restantes dans la volée (1 à 3).</param>
    /// <param name="doubleOut">Impose de terminer sur un double.</param>
    /// <param name="maxOptions">Nombre de suggestions à retenir au plus.</param>
    public static IReadOnlyList<string> GetCheckoutOptions(
        int score,
        int dartsRemaining = 3,
        bool doubleOut = true,
        int maxOptions = 3)
    {
        if (score is < 2 or > MaxCheckout) return [];
        if (dartsRemaining is < 1 or > 3) return [];

        return Options.GetOrAdd(
            (score, dartsRemaining, doubleOut, maxOptions),
            static key => FindOptions(key.Score, key.Darts, key.DoubleOut, key.Max));
    }

    private static IReadOnlyList<string> FindOptions(int score, int dartsRemaining, bool doubleOut, int maxOptions)
    {
        // Liste sans doublon qui garde l'ordre d'ajout.
        var options = new List<string>();

        var finishers = doubleOut ? FinishTargets : SetupTargets;
        foreach (var finisher in finishers)
        {
            if (finisher.Points != score) continue;
            options.Add(finisher.Label);
            break;
        }

        if (dartsRemaining > 1)
        {
            foreach (var setup in SetupTargets)
            {
                if (options.Count >= maxOptions) break;
                var rest = score - setup.Points;
                if (rest < 2) continue;
                var tail = Solve(rest, dartsRemaining - 1, doubleOut);
                if (tail is null) continue;

                var label = Describe(Prepend(setup, tail));
                if (!options.Contains(label)) options.Add(label);
            }
        }

        return options.Count <= maxOptions ? options : options.GetRange(0, Math.Max(0, maxOptions));
    }

    private static List<Segment>? Solve(int score, int darts, bool doubleOut)
    {
        if (darts <= 0) return null;

        var finishers = doubleOut ? FinishTargets : SetupTargets;
        // Finition directe sur la dernière fléchette.
        foreach (var finisher in finishers)
        {
            if (finisher.Points == score) return [finisher];
        }

        if (darts == 1) return null;

        // Sinon on place une fléchette de préparation et on retente avec une de moins.
        foreach (var setup in SetupTargets)
        {
            var rest = score - setup.Points;
            if (rest < 2) continue;
            var tail = Solve(rest, darts - 1, doubleOut);
            if (tail is null) continue;
            return Prepend(setup, tail);
        }
        return null;
    }

    private static List<Segment> Prepend(Segment first, List<Segment> tail)
    {
        var route = new List<Segment>(tail.Count + 1) { first };
        route.AddRange(tail);
        return route;
    }

    private static string Describe(List<Segment> route) => string.Join(" ", route.Select(s => s.Label));

    private static Segment[] BuildSetupTargets()
    {
        var targets = new List<Segment>(62);
        // Les triples d'abord (on enlève un maximum), en descendant.
        for (var n = 20; n >= 1; n--) targets.Add(new Segment(n, 3));
        targets.Add(new Segment(25, 2)); // Double bull = 50
        for (var n = 20; n >= 1; n--) targets.Add(new Segment(n, 2));
        targets.Add(new Segment(25, 1));
        for (var n = 20; n >= 1; n--) targets.Add(new Segment(n, 1));
        return targets.ToArray();
    }

    private static Segment[] BuildFinishTargets()
    {
        var targets = new List<Segment>(21);
        for (var n = 20; n >= 1; n--) targets.Add(new Segment(n, 2));
        targets.Add(new Segment(25, 2));
        return targets.ToArray();
    }
}
