namespace SambarreyDart.Presentation.Audio;

/// <summary>Choix de la phrase du commentateur pour un évènement de jeu.</summary>
public static class GameAnnouncements
{
    /// <summary>
    /// Phrase à prononcer pour un évènement : la phrase perso de la fiche joueur si elle
    /// existe, sinon la personnalité du prénom, sinon le commentaire générique.
    /// Null si l'évènement ne se commente pas.
    /// </summary>
    public static Announcement? For(GameSoundEvent gameEvent, Random? random = null)
    {
        if (gameEvent.CustomPhrase is { } customPhrase)
        {
            return new Announcement(customPhrase);
        }

        if (gameEvent.Moment is not { } moment)
        {
            return null;
        }

        var persona = PlayerPersonas.ForName(gameEvent.PlayerName);
        return persona.Pick(moment, gameEvent.PlayerName, random: random)
            ?? PlayerPersonas.FallbackFor(persona, moment, gameEvent.PlayerName, random);
    }
}
