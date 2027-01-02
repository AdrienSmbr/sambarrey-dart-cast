namespace SambarreyDart.Presentation.Services;

/// <summary>
/// Dialogues simples (information, confirmation). Les dialogues riches d'un écran (configuration de partie…)
/// restent pilotés par l'état de son ViewModel.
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

    /// <summary>Message bref et non bloquant, en bas de l'écran.</summary>
    void Toast(string message);
}
