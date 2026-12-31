namespace SambarreyDart.Presentation.Input;

/// <summary>Règles du pavé de saisie unique, partagé par le 301/501, le Cricket et le Killer.</summary>
public static class NumpadLabel
{
    /// <summary>Une volée, partout dans l'app : trois fléchettes puis on passe la main.</summary>
    public const int DartsPerTurn = 3;

    /// <summary>Le triple n'existe pas au bull : on retombe sur le double bull.</summary>
    public static int BullMultiplier(int selectedMultiplier) => selectedMultiplier > 2 ? 2 : selectedMultiplier;
}
