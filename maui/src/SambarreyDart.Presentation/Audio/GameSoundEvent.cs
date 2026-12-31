using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Ce qui vient de se passer en jeu.
///
/// L'évènement porte le bruitage à jouer et le <see cref="AnnounceMoment"/> correspondant ; la
/// phrase exacte et son intonation viennent ensuite de la personnalité du joueur
/// (voir <see cref="PlayerPersonas"/>), pour que chacun ait son propre commentateur.
/// </summary>
public abstract record GameSoundEvent(string PlayerName)
{
    /// <summary>Au-delà, la volée est saluée (« plus de 70 au 301 »).</summary>
    public const int GoodTurnThreshold = 70;

    /// <summary>En dessous, la volée se fait chambrer.</summary>
    public const int BadTurnThreshold = 10;

    /// <summary>Bruitage à jouer, ou null si l'évènement reste silencieux.</summary>
    public abstract GameSound? Sound { get; }

    /// <summary>Moment à commenter, ou null si le commentateur n'a pas à réagir.</summary>
    public abstract AnnounceMoment? Moment { get; }

    /// <summary>Phrase personnalisée saisie sur la fiche du joueur : prioritaire sur la persona.</summary>
    public virtual string? CustomPhrase => null;

    public sealed record ThrowRegistered(string PlayerName, DartThrowDisplay Dart) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound =>
            // Un raté reste silencieux : le bruitage soulignait l'échec à
            // chaque fléchette manquée, ce qui plombait l'ambiance plus que
            // le jeu lui-même. Le commentaire vocal (WeakThrow) suffit.
            Dart.BaseValue == 0 ? null
            : Dart.BaseValue == 25 ? GameSound.Bull
            : Dart.Multiplier == 3 ? GameSound.Triple
            : GameSound.DartThrow;

        public override AnnounceMoment? Moment =>
            Dart.BaseValue == 0 ? AnnounceMoment.WeakThrow
            : Dart.BaseValue == 25 || Dart.Multiplier == 3 || Dart.Points >= 40 ? AnnounceMoment.GoodThrow
            : AnnounceMoment.NormalThrow;
    }

    public sealed record TurnStarted(string PlayerName, string? CustomPhrase = null) : GameSoundEvent(PlayerName)
    {
        public override string? CustomPhrase { get; } = CustomPhrase;

        public override GameSound? Sound => GameSound.TurnChange;

        public override AnnounceMoment? Moment => AnnounceMoment.TurnStart;
    }

    /// <summary>Bilan de la volée qui vient de s'achever.</summary>
    /// <param name="PlayerName">Joueur qui vient de finir sa volée.</param>
    /// <param name="Scored">Total marqué sur les 3 fléchettes (X01) ou nombre d'impacts utiles.</param>
    /// <param name="WasEmpty">Vrai si les 3 fléchettes n'ont rien rapporté.</param>
    public sealed record TurnFinished(string PlayerName, int Scored, bool WasEmpty) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => null;

        public override AnnounceMoment? Moment =>
            WasEmpty ? AnnounceMoment.EmptyTurn
            : Scored >= GoodTurnThreshold ? AnnounceMoment.GoodTurn
            : Scored <= BadTurnThreshold ? AnnounceMoment.BadTurn
            : AnnounceMoment.NormalThrow;
    }

    /// <summary>
    /// La volée entière jetée d'un coup, par le bouton « 3 MERDE ».
    ///
    /// Même bilan qu'un raté pour le commentateur (c'est une volée à jeter),
    /// mais l'annonce de saisie, elle, dit « trois merdes » au lieu de répéter
    /// « raté » : un seul appui, une seule annonce.
    /// </summary>
    public sealed record TripleMiss(string PlayerName) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => null;

        public override AnnounceMoment? Moment => AnnounceMoment.WeakThrow;
    }

    public sealed record Bust(string PlayerName) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => GameSound.Bust;

        public override AnnounceMoment? Moment => AnnounceMoment.Bust;
    }

    public sealed record BecameKiller(string PlayerName) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => GameSound.BecameKiller;

        public override AnnounceMoment? Moment => AnnounceMoment.BecameKiller;
    }

    public sealed record Eliminated(string PlayerName) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => GameSound.Eliminated;

        public override AnnounceMoment? Moment => AnnounceMoment.Eliminated;
    }

    public sealed record Victory(string PlayerName) : GameSoundEvent(PlayerName)
    {
        public override GameSound? Sound => GameSound.Victory;

        public override AnnounceMoment? Moment => AnnounceMoment.Victory;
    }

    /// <summary>Annulation du dernier lancer : un bruitage, aucun commentaire.</summary>
    public sealed record UndoPerformed() : GameSoundEvent(string.Empty)
    {
        public static UndoPerformed Instance { get; } = new();

        public override GameSound? Sound => GameSound.Undo;

        public override AnnounceMoment? Moment => null;
    }
}
