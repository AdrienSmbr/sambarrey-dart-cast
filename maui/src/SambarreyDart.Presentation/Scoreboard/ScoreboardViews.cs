using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Scoreboard;

// Ce que chaque morceau de l'écran de partie affiche. Des valeurs figées, comparables par contenu :
// un lancer ne redessine que les morceaux dont la valeur a changé.

/// <summary>Celui qui lance : un joueur, ou une équipe en duo.</summary>
/// <param name="Badge">Texte de la pastille (nom du joueur, numéro de l'équipe).</param>
/// <param name="Members">Coéquipiers, en duo seulement.</param>
public sealed record TurnView(string Prefix, string Name, string Badge, string ColorHex, string? Members);

/// <summary>Les trois cases de la volée ; <c>null</c> pour une fléchette pas encore lancée.</summary>
/// <param name="Total">Points déjà marqués, en 301/501 seulement.</param>
public sealed record DartsView(string? First, string? Second, string? Third, int? Total);

/// <param name="Options">Sorties possibles, la meilleure en premier ; vide s'il faut d'abord se placer.</param>
public sealed record CheckoutView(ValueList<string> Options);

/// <summary>Grande carte de celui qui lance, en 301/501.</summary>
public sealed record X01ActiveView(
    TurnView Turn, int Score, string? Average, DartsView Darts, CheckoutView? Checkout, string? Bust);

/// <summary>Ligne d'un adversaire en 301/501.</summary>
public sealed record X01RowView(
    long Key, string Name, string Badge, string ColorHex, string? Members, int Score, int? LastTurn, string? Average);

/// <summary>Volée en cours, sous le tableau du Cricket et du Killer.</summary>
public sealed record TurnBarView(TurnView Turn, DartsView Darts);

/// <summary>Colonne du Cricket : un joueur, ou une équipe entière en duo.</summary>
/// <param name="Marks">Touches de 0 à 3, dans l'ordre des cibles.</param>
public sealed record CricketColumnView(
    long Key, string Title, string Badge, string ColorHex, int Score, ValueList<int> Marks, bool IsActive);

public enum KillerStatus
{
    /// <summary>Killer classique : cherche encore ses trois touches.</summary>
    Climbing,
    Killer,

    /// <summary>Killer compétitif : un nombre de vies, sans plafond.</summary>
    Lives,
    Eliminated,
}

public sealed record KillerCardView(
    long Key, string Name, string ColorHex, int Target, int Touches, KillerStatus Status, bool IsActive);

/// <summary>Un chiffre d'une équipe et ses vies. À zéro il est barré, mais son joueur lance toujours.</summary>
public sealed record KillerTargetView(long Key, string Name, string ColorHex, int Target, int Lives, bool IsDown);

public sealed record KillerTeamView(
    int Team, string Name, string ColorHex, int TotalLives, bool IsOut, bool IsActive, ValueList<KillerTargetView> Targets);

/// <summary>Bandeau du pavé seul : qui lance, et son repère chiffré.</summary>
/// <param name="Headline">Score restant ou points, ou chiffre à défendre au Killer.</param>
public sealed record StripView(TurnView Turn, string Headline, DartsView Darts, CheckoutView? Checkout, string? Bust);

/// <summary>Case du tirage ; <c>Owner</c> désigne le joueur qui a déjà ce chiffre.</summary>
public sealed record DrawCellView(int Number, string? Owner, string? OwnerColorHex);

public sealed record KillerDrawView(long PlayerId, string Name, string ColorHex, ValueList<DrawCellView> Cells)
{
    /// <summary>Un chiffre encore libre, au hasard ; <c>null</c> s'il n'en reste aucun.</summary>
    public int? PickFreeNumber(Random random)
    {
        var free = Cells.Where(cell => cell.Owner is null).ToList();
        return free.Count == 0 ? null : free[random.Next(free.Count)].Number;
    }
}

/// <param name="IsVoid">Le roi s'est fait sortir : la partie est déclarée nulle.</param>
public sealed record VictoryView(
    string Title, string Winner, string Badge, string ColorHex, string? Members, string Sentence, bool IsKing, bool IsVoid);
