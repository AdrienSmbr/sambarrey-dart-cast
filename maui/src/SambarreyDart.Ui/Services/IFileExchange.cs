namespace SambarreyDart.Ui.Services;

/// <summary>Échange de fichiers avec l'appareil (export et import de la base). L'app fournit l'implémentation.</summary>
public interface IFileExchange
{
    /// <summary>Propose d'enregistrer ou de partager le contenu écrit par <paramref name="write"/>.</summary>
    /// <returns>Faux si l'utilisateur a renoncé ou si l'appareil ne sait pas partager.</returns>
    Task<bool> ShareAsync(string fileName, Func<Stream, Task> write);

    /// <summary>Fait choisir un fichier ; <c>null</c> si l'utilisateur a renoncé. L'appelant libère le flux.</summary>
    Task<PickedFile?> PickAsync();
}

/// <summary>Un fichier choisi, copié dans un endroit lisible par l'app.</summary>
public sealed record PickedFile(string Name, string Path);
