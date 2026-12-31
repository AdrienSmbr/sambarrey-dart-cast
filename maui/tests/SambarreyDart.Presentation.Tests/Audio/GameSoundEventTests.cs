using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

/// <summary>
/// Classement des évènements de jeu en bruitage + moment d'annonce.
///
/// C'est ce qui décide si le commentateur félicite, chambre ou se tait. Les
/// seuils sont des choix de jeu, pas des détails techniques : les figer ici évite
/// qu'un réglage se perde au fil des retouches.
/// </summary>
public class GameSoundEventTests
{
    private static GameSoundEvent.ThrowRegistered ThrowOf(int baseValue, int multiplier) =>
        new("Adrien", new DartThrowDisplay(baseValue, multiplier));

    [Fact]
    public void Un_rate_reste_silencieux_mais_est_quand_meme_annonce_comme_faible()
    {
        var gameEvent = ThrowOf(0, 1);

        Assert.Null(gameEvent.Sound);
        Assert.Equal(AnnounceMoment.WeakThrow, gameEvent.Moment);
    }

    [Fact]
    public void Le_bull_et_le_triple_ont_leur_propre_son()
    {
        Assert.Equal(GameSound.Bull, ThrowOf(25, 1).Sound);
        Assert.Equal(GameSound.Triple, ThrowOf(20, 3).Sound);
        Assert.Equal(GameSound.DartThrow, ThrowOf(12, 1).Sound);
        // Le bull passe avant le multiplicateur.
        Assert.Equal(GameSound.Bull, ThrowOf(25, 2).Sound);
        Assert.Equal(GameSound.DartThrow, ThrowOf(20, 2).Sound);
    }

    [Fact]
    public void Un_lancer_est_salue_a_partir_de_quarante_points()
    {
        Assert.Equal(AnnounceMoment.GoodThrow, ThrowOf(20, 2).Moment);   // 40 pile
        Assert.Equal(AnnounceMoment.NormalThrow, ThrowOf(19, 2).Moment); // 38
        // Un triple ou un bull sont salués quel que soit leur total.
        Assert.Equal(AnnounceMoment.GoodThrow, ThrowOf(5, 3).Moment);
        Assert.Equal(AnnounceMoment.GoodThrow, ThrowOf(25, 1).Moment);
    }

    [Fact]
    public void Un_tour_a_vide_est_signale_avant_tout_le_reste()
    {
        var gameEvent = new GameSoundEvent.TurnFinished("Adrien", Scored: 0, WasEmpty: true);

        Assert.Equal(AnnounceMoment.EmptyTurn, gameEvent.Moment);
        // Pas de bruitage sur le bilan de volée : seule la voix commente.
        Assert.Null(gameEvent.Sound);
    }

    [Fact]
    public void Une_volee_est_saluee_ou_chambree_de_part_et_d_autre_de_ses_seuils()
    {
        static AnnounceMoment? MomentFor(int scored) =>
            new GameSoundEvent.TurnFinished("Adrien", scored, WasEmpty: false).Moment;

        // Valeurs écrites en dur volontairement : passer par les constantes ferait
        // bouger l'attendu en même temps que le réglage, et le test ne vérifierait
        // plus rien. Ce sont bien 70 et 10 qui sont figés ici.
        Assert.Equal(AnnounceMoment.GoodTurn, MomentFor(70));
        Assert.Equal(AnnounceMoment.NormalThrow, MomentFor(69));
        Assert.Equal(AnnounceMoment.GoodTurn, MomentFor(180));
        Assert.Equal(AnnounceMoment.BadTurn, MomentFor(10));
        Assert.Equal(AnnounceMoment.NormalThrow, MomentFor(11));
        Assert.Equal(AnnounceMoment.BadTurn, MomentFor(3));
        // Entre les deux, rien de remarquable à dire.
        Assert.Equal(AnnounceMoment.NormalThrow, MomentFor(45));
    }

    [Fact]
    public void Les_seuils_sont_ceux_avec_lesquels_le_jeu_a_ete_regle()
    {
        Assert.Equal(70, GameSoundEvent.GoodTurnThreshold);
        Assert.Equal(10, GameSoundEvent.BadTurnThreshold);
    }

    [Fact]
    public void La_phrase_perso_de_la_fiche_joueur_ne_vaut_que_pour_le_debut_de_tour()
    {
        var withPhrase = new GameSoundEvent.TurnStarted("Adrien", CustomPhrase: "A toi de jouer patron");
        Assert.Equal("A toi de jouer patron", withPhrase.CustomPhrase);
        Assert.Null(new GameSoundEvent.TurnStarted("Adrien").CustomPhrase);

        // Ailleurs, c'est la persona qui parle.
        Assert.Null(new GameSoundEvent.Victory("Adrien").CustomPhrase);
        Assert.Null(ThrowOf(20, 3).CustomPhrase);
    }

    [Fact]
    public void Annuler_fait_un_bruit_mais_ne_dit_rien()
    {
        Assert.Equal(GameSound.Undo, GameSoundEvent.UndoPerformed.Instance.Sound);
        // Annuler n'est pas un fait de jeu : le commentateur n'a pas à réagir.
        Assert.Null(GameSoundEvent.UndoPerformed.Instance.Moment);
        Assert.Equal(string.Empty, GameSoundEvent.UndoPerformed.Instance.PlayerName);
    }

    [Fact]
    public void Chaque_fait_de_jeu_porte_son_bruitage_et_son_moment()
    {
        GameSoundEvent turnStarted = new GameSoundEvent.TurnStarted("Laura");
        Assert.Equal(GameSound.TurnChange, turnStarted.Sound);
        Assert.Equal(AnnounceMoment.TurnStart, turnStarted.Moment);

        GameSoundEvent bust = new GameSoundEvent.Bust("Laura");
        Assert.Equal(GameSound.Bust, bust.Sound);
        Assert.Equal(AnnounceMoment.Bust, bust.Moment);

        GameSoundEvent becameKiller = new GameSoundEvent.BecameKiller("Laura");
        Assert.Equal(GameSound.BecameKiller, becameKiller.Sound);
        Assert.Equal(AnnounceMoment.BecameKiller, becameKiller.Moment);

        GameSoundEvent eliminated = new GameSoundEvent.Eliminated("Laura");
        Assert.Equal(GameSound.Eliminated, eliminated.Sound);
        Assert.Equal(AnnounceMoment.Eliminated, eliminated.Moment);

        GameSoundEvent victory = new GameSoundEvent.Victory("Laura");
        Assert.Equal(GameSound.Victory, victory.Sound);
        Assert.Equal(AnnounceMoment.Victory, victory.Moment);
    }

    [Fact]
    public void La_volee_jetee_d_un_coup_reste_silencieuse_et_se_commente_comme_un_rate()
    {
        var tripleMiss = new GameSoundEvent.TripleMiss("Laura");

        Assert.Null(tripleMiss.Sound);
        Assert.Equal(AnnounceMoment.WeakThrow, tripleMiss.Moment);
    }

    [Fact]
    public void Les_noms_de_clips_des_bruitages_sont_ceux_des_fichiers_fournis()
    {
        var names = GameSoundExtensions.All.ToDictionary(sound => sound, sound => sound.ResourceName());

        Assert.Equal(10, names.Count);
        Assert.Equal(Enum.GetValues<GameSound>(), GameSoundExtensions.All);
        Assert.Equal("sfx_dart_throw", names[GameSound.DartThrow]);
        Assert.Equal("sfx_dart_miss", names[GameSound.DartMiss]);
        Assert.Equal("sfx_triple", names[GameSound.Triple]);
        Assert.Equal("sfx_bull", names[GameSound.Bull]);
        Assert.Equal("sfx_bust", names[GameSound.Bust]);
        Assert.Equal("sfx_turn_change", names[GameSound.TurnChange]);
        Assert.Equal("sfx_undo", names[GameSound.Undo]);
        Assert.Equal("sfx_became_killer", names[GameSound.BecameKiller]);
        // `sfx_death` et non `sfx_eliminated` : c'est le nom du fichier fourni.
        Assert.Equal("sfx_death", names[GameSound.Eliminated]);
        Assert.Equal("sfx_victory", names[GameSound.Victory]);
    }

    [Fact]
    public void Deux_evenements_identiques_sont_egaux()
    {
        Assert.Equal(ThrowOf(20, 3), ThrowOf(20, 3));
        Assert.NotEqual(ThrowOf(20, 3), ThrowOf(20, 2));
        Assert.NotEqual<GameSoundEvent>(new GameSoundEvent.Bust("Adrien"), new GameSoundEvent.Victory("Adrien"));
    }
}
