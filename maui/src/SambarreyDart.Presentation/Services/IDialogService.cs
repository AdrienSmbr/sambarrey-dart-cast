namespace SambarreyDart.Presentation.Services;

/// <summary>
/// Dialogues simples (information, confirmation, saisie, choix). Les dialogues riches d'un écran
/// (configuration de partie, saisie d'un match d'olympiade…) restent pilotés par l'état de son ViewModel.
/// </summary>
public interface IDialogService
{
    Task AlertAsync(string title, string message, string accept = "OK");

    Task<bool> ConfirmAsync(
        string title,
        string message,
        string accept = "Confirmer",
        string cancel = "Annuler",
        bool isDestructive = false);

    /// <summary>Saisie d'un texte ; null si annulé.</summary>
    Task<string?> PromptAsync(
        string title,
        string? message = null,
        string? initialValue = null,
        string? placeholder = null,
        string accept = "Valider",
        string cancel = "Annuler");

    /// <summary>Choix dans une liste ; renvoie l'index choisi, ou null si annulé.</summary>
    Task<int?> ChooseAsync(string title, IReadOnlyList<string> options, string cancel = "Annuler");

    /// <summary>Message bref et non bloquant, en bas de l'écran.</summary>
    void Toast(string message);
}
