namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Lecture des clips audio embarqués, désignés par leur nom sans extension : bruitages
/// (<c>sfx_*</c>), chiffres (<c>voice_num_*</c>) et voix enregistrées des personas (<c>voice_*</c>).
/// L'app fournit l'implémentation.
///
/// Les clips sont des ressources remplaçables et facultatives : il est normal qu'un nom ne
/// corresponde à aucun fichier. Les méthodes peuvent être appelées depuis n'importe quel fil
/// et ne doivent pas bloquer : elles sont appelées au moment où l'on tape un score.
/// </summary>
public interface ISoundPlayer
{
    /// <summary>
    /// Vrai si un clip de ce nom est embarqué. Appelé à chaque lancer : la réponse doit être
    /// immédiate (à mettre en cache si la recherche coûte).
    /// </summary>
    bool HasClip(string name);

    /// <summary>
    /// Joue le clip. La tâche se termine à la fin de la lecture ; plusieurs clips peuvent sortir
    /// en même temps (un bruitage et un chiffre, par exemple). Annuler le jeton coupe ce clip-là,
    /// et lui seul.
    /// </summary>
    /// <param name="name">Nom du clip, sans extension.</param>
    /// <param name="volume">Volume entre 0 et 1.</param>
    /// <param name="cancellationToken">Coupe la lecture de ce clip.</param>
    Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default);

    /// <summary>Coupe tout ce qui est en train de sortir.</summary>
    void StopAll();
}
