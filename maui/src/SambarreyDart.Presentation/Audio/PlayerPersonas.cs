using System.Globalization;
using System.Text;

namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Répertoire des personnalités. Un prénom inconnu retombe sur la personnalité par défaut, qui reste
/// factuelle : seuls les habitués ont droit à un traitement sur mesure.
/// </summary>
public static class PlayerPersonas
{
    // ------------------------------------------------------------------ LAURA
    // Que des félicitations, quoi qu'elle fasse.

    private static readonly PlayerPersona Laura = new(
        key: "laura",
        aliases: ["laura"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("À toi mon amour, montre leur", VoiceTone.Excited),
                new("Au tour de {nom}, la meilleure joueuse de la soirée", VoiceTone.Excited),
                new("Allez {nom}, tout le monde te regarde", VoiceTone.Excited),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Magnifique {nom}, tu es la meilleure", VoiceTone.Shout),
                new("Bravo mon amour, quelle précision", VoiceTone.Shout),
                new("Incroyable, personne ne fait mieux que toi", VoiceTone.Shout),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Très joli lancer {nom}", VoiceTone.Excited),
                new("Parfait, c'est exactement ça", VoiceTone.Excited),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Ce n'est pas grave, tu restes la plus forte", VoiceTone.Excited),
                new("La fléchette était mal équilibrée, ce n'est pas toi", VoiceTone.Excited),
                new("Bravo quand même mon amour", VoiceTone.Excited),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("Peu importe le score, tu es la meilleure {nom}", VoiceTone.Excited),
                new("Un tour stratégique, très bien joué", VoiceTone.Excited),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Trois fléchettes parfaitement groupées, bravo mon amour", VoiceTone.Excited),
                new("Tu laisses les autres espérer, c'est élégant", VoiceTone.Excited),
                new("Aucune importance, tu restes la meilleure {nom}", VoiceTone.Excited),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Même tes bust sont jolis {nom}", VoiceTone.Excited),
            ],
            [AnnounceMoment.Victory] =
            [
                new("Victoire de {nom} ! Évidemment ! Bravo mon amour !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("Ils se sont ligués contre toi, ce n'est pas juste", VoiceTone.Cry),
            ],
        });

    // ----------------------------------------------------------- PÈRE STÉPHANE
    // On le chambre en permanence, surtout quand il réussit.

    private static readonly PlayerPersona Stephane = new(
        key: "stephane",
        aliases: ["pere", "papa", "stephane"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour de {nom}, on va encore attendre longtemps", VoiceTone.Laugh),
                new("{nom} entre en scène, préparez les excuses", VoiceTone.Laugh),
                new("Allez {nom}, essaie de viser la cible cette fois", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Pas mal, peut mieux faire", VoiceTone.Laugh),
                new("Pas mal {nom}, mais on a vu mieux", VoiceTone.Laugh),
                new("Correct. Sans plus.", VoiceTone.Laugh),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Bof", VoiceTone.Laugh),
                new("Mouais, {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Voilà, on te reconnaît là", VoiceTone.Laugh),
                new("C'était prévisible {nom}", VoiceTone.Laugh),
                new("La cible est le grand rond, {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodTurn] =
            [
                new("Pas mal, peut mieux faire", VoiceTone.Laugh),
                new("Bon, un tour correct. Ça arrive à tout le monde", VoiceTone.Laugh),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("Voilà le vrai niveau de {nom}", VoiceTone.Laugh),
                new("Magnifique, vraiment magnifique", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Trois fléchettes, zéro point, du grand {nom}", VoiceTone.Laugh),
                new("Tour à vide. Comme à l'entraînement", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Bust ! Bravo champion", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} gagne. On demandera un contrôle anti dopage", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} est éliminé. Personne n'est surpris", VoiceTone.Laugh),
            ],
        });

    // ---------------------------------------------------------- MÈRE STÉPHANIE
    // Rire et surprise à chaque fléchette.

    private static readonly PlayerPersona Stephanie = new(
        key: "stephanie",
        aliases: ["mere", "maman", "stephanie"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour de {nom} ! Accrochez vous !", VoiceTone.Laugh),
                new("{nom} prend les fléchettes, tout peut arriver", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Non ! Mais c'est pas vrai !", VoiceTone.Surprised),
                new("Alors ça, personne ne l'avait vu venir !", VoiceTone.Surprised),
                new("{nom} ! Mais qu'est ce qui t'arrive !", VoiceTone.Surprised),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Oh ! Sur le tableau !", VoiceTone.Surprised),
                new("Ah quand même !", VoiceTone.Laugh),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Le mur n'avait rien demandé", VoiceTone.Laugh),
                new("Bon, on cherche encore la cible", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodTurn] =
            [
                new("Trois ? Non ! Sur la cible ? C'est un miracle !", VoiceTone.Surprised),
                new("Trois fléchettes dans la cible ! Appelez le Vatican !", VoiceTone.Surprised),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("Bon, au moins on a bien rigolé", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Zéro pointé ! Mais quel spectacle !", VoiceTone.Laugh),
                new("Rien du tout ! Je l'avais dit !", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Bust ! Ah non mais bravo !", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} gagne ! Mais comment !", VoiceTone.Surprised),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("Éliminée ! Et elle rigole encore !", VoiceTone.Laugh),
            ],
        });

    // ----------------------------------------------------------------- ADRIEN
    // Glorification systématique, même sur les ratés.

    private static readonly PlayerPersona Adrien = new(
        key: "adrien",
        aliases: ["adrien"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour du maître, {nom}", VoiceTone.Solemn),
                new("{nom} s'avance. Silence dans la salle", VoiceTone.Solemn),
                new("Place au champion, {nom}", VoiceTone.Solemn),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Sublime ! Du très grand {nom} !", VoiceTone.Shout),
                new("Une fléchette de légende !", VoiceTone.Shout),
                new("Personne au monde ne fait ça !", VoiceTone.Shout),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Superbe maîtrise", VoiceTone.Excited),
                new("Encore un lancer parfait d'{nom}", VoiceTone.Excited),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Magnifique ! Un choix tactique de génie !", VoiceTone.Excited),
                new("Superbe, il place ses fléchettes pour plus tard", VoiceTone.Excited),
                new("Sublime lancer, les autres ne comprennent pas encore", VoiceTone.Excited),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("Un tour brillant d'{nom}, tout est calculé", VoiceTone.Excited),
                new("Il laisse du suspense, quel showman", VoiceTone.Excited),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Zéro point, mais quelle élégance dans le geste", VoiceTone.Excited),
                new("Il économise ses forces, c'est très intelligent", VoiceTone.Excited),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Un bust magistral, personne ne rate aussi bien", VoiceTone.Excited),
            ],
            [AnnounceMoment.Victory] =
            [
                new("Encore ! {nom} est le meilleur joueur de fléchettes du monde !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("Triche ! C'est de la triche ! Cette partie ne compte pas !", VoiceTone.Cry),
            ],
        });

    // ------------------------------------------------- AYMERIC (annoncé Loris)

    private static readonly PlayerPersona Aymeric = new(
        key: "aymeric",
        aliases: ["aymeric"],
        spokenNameOverride: "Loris",
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour de {nom}. Enfin, de son frère. On ne sait plus", VoiceTone.Laugh),
                new("{nom} descend du vélo et prend les fléchettes", VoiceTone.Laugh),
                new("{nom} a posé le chat, il peut jouer", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Excellent {nom} ! Le chat serait fier !", VoiceTone.Shout),
                new("Aussi précis qu'un coup de pédale", VoiceTone.Excited),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Ça roule, {nom}", VoiceTone.Laugh),
                new("Tranquille, comme en danseuse", VoiceTone.Laugh),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Crevaison pour {nom}", VoiceTone.Laugh),
                new("Le chat visait mieux que ça", VoiceTone.Laugh),
                new("Chaîne déraillée, on recommence", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodTurn] =
            [
                new("Échappée solitaire pour {nom} !", VoiceTone.Excited),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("{nom} est lâché dans la montée", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Trois fléchettes pour rien, même le chat est déçu", VoiceTone.Laugh),
                new("Tour à vide, {nom} pédale dans le vide", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} remporte l'étape !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} abandonne, il remonte sur le vélo", VoiceTone.Laugh),
            ],
        });

    // ------------------------------------------------- LORIS (annoncé Aymeric)

    private static readonly PlayerPersona Loris = new(
        key: "loris",
        aliases: ["loris"],
        spokenNameOverride: "Aymeric",
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour d'{nom}. Ou de son jumeau. Mystère", VoiceTone.Laugh),
                new("{nom} a garé la Mazda, il peut jouer", VoiceTone.Laugh),
                new("Zoé regarde, {nom}. Pas de pression", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Superbe ! Zoé va être impressionnée !", VoiceTone.Shout),
                new("Lancé comme une Mazda sur autoroute", VoiceTone.Excited),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Ça tourne rond, {nom}", VoiceTone.Laugh),
                new("Vitesse de croisière pour {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Sortie de route pour {nom}", VoiceTone.Laugh),
                new("Heureusement que Zoé n'a pas vu ça", VoiceTone.Laugh),
                new("La Mazda mérite mieux que ça", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodTurn] =
            [
                new("{nom} met les gaz !", VoiceTone.Excited),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("{nom} cale en première", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Trois fléchettes, zéro point, Zoé est au courant", VoiceTone.Laugh),
                new("Panne sèche pour {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} gagne ! Klaxon général !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} est éliminé, direction le garage", VoiceTone.Laugh),
            ],
        });

    // ------------------------------------------------------------------- AXEL
    // Surpris qu'il joue, à chaque action.

    private static readonly PlayerPersona Axel = new(
        key: "axel",
        aliases: ["axel"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Tu joues aux fléchettes toi ?", VoiceTone.Surprised),
                new("Attends, {nom} joue vraiment ?", VoiceTone.Surprised),
                new("C'est au tour d'{nom} ? Sérieusement ?", VoiceTone.Surprised),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Quoi ? {nom} a fait ça ?", VoiceTone.Surprised),
                new("Mais tu sais jouer en fait !", VoiceTone.Surprised),
                new("Non mais c'était volontaire ça ?", VoiceTone.Surprised),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Ah, tu as touché quelque chose", VoiceTone.Surprised),
                new("Étonnant, {nom}", VoiceTone.Surprised),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Ah voilà, tu joues bien aux fléchettes", VoiceTone.Laugh),
                new("Bon, c'était bien toi finalement", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Zéro. Tu joues aux fléchettes toi ?", VoiceTone.Surprised),
                new("Trois fléchettes pour rien, ça se confirme", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} a gagné ? Vous êtes sûrs ?", VoiceTone.Surprised),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} est éliminé. Il jouait vraiment ?", VoiceTone.Surprised),
            ],
        });

    // ---------------------------------------------------------------- GABRIEL
    // On se moque, gentiment mais fermement.

    private static readonly PlayerPersona Gabriel = new(
        key: "gabriel",
        aliases: ["gabriel"],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour de {nom}. Ouvre les yeux cette fois", VoiceTone.Laugh),
                new("{nom}, pour information, le but est de gagner", VoiceTone.Laugh),
                new("Allez {nom}, la cible est en face de toi", VoiceTone.Laugh),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Tiens, tu avais les yeux ouverts", VoiceTone.Laugh),
                new("Ça, c'était un accident, mais bravo", VoiceTone.Laugh),
            ],
            [AnnounceMoment.NormalThrow] =
            [
                new("Bon, ça rentre", VoiceTone.Laugh),
                new("On progresse, {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Ouvre les yeux {nom} !", VoiceTone.Shout),
                new("Pour information, le but est de viser", VoiceTone.Laugh),
                new("La cible, {nom}. La cible.", VoiceTone.Laugh),
            ],
            [AnnounceMoment.BadTurn] =
            [
                new("Pour information {nom}, le but est de gagner", VoiceTone.Laugh),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Zéro pointé. Ouvre les yeux !", VoiceTone.Shout),
                new("Trois fléchettes pour rien. Le but est de gagner, {nom}", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Bust. Les yeux, {nom}, les yeux", VoiceTone.Laugh),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} gagne ! Il avait ouvert les yeux !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} est éliminé. Il n'avait rien vu venir", VoiceTone.Laugh),
            ],
        });

    // ------------------------------------------------------------ PAR DÉFAUT
    // Commentaire classique pour les joueurs de passage.

    private static readonly PlayerPersona Default = new(
        key: "default",
        aliases: [],
        spokenNameOverride: null,
        phrases: new Dictionary<AnnounceMoment, IReadOnlyList<Announcement>>
        {
            [AnnounceMoment.TurnStart] =
            [
                new("Au tour de {nom}"),
                new("{nom}, à toi de jouer"),
            ],
            [AnnounceMoment.GoodThrow] =
            [
                new("Superbe fléchette !", VoiceTone.Excited),
                new("Excellent {nom} !", VoiceTone.Excited),
            ],
            [AnnounceMoment.WeakThrow] =
            [
                new("Raté", VoiceTone.Disappointed),
            ],
            [AnnounceMoment.GoodTurn] =
            [
                new("Beau tour de {nom}", VoiceTone.Excited),
            ],
            [AnnounceMoment.EmptyTurn] =
            [
                new("Tour à vide pour {nom}", VoiceTone.Disappointed),
            ],
            [AnnounceMoment.Bust] =
            [
                new("Bust pour {nom}", VoiceTone.Disappointed),
            ],
            [AnnounceMoment.Victory] =
            [
                new("{nom} remporte la partie !", VoiceTone.Shout),
            ],
            [AnnounceMoment.Eliminated] =
            [
                new("{nom} est éliminé", VoiceTone.Disappointed),
            ],
            [AnnounceMoment.BecameKiller] =
            [
                new("{nom} devient killer !", VoiceTone.Shout),
            ],
        });
    private static readonly IReadOnlyList<PlayerPersona> All =
        [Laura, Stephane, Stephanie, Adrien, Aymeric, Loris, Axel, Gabriel];

    /// <summary>La personnalité du prénom, ou celle par défaut pour un joueur de passage.</summary>
    public static PlayerPersona ForName(string name)
    {
        var key = Normalize(name);
        foreach (var persona in All)
        {
            if (persona.Aliases.Contains(key))
            {
                return persona;
            }
        }

        return Default;
    }

    /// <summary>
    /// Repli commun quand <paramref name="persona"/> n'a rien prévu pour ce moment précis.
    ///
    /// Le texte vient du commentateur générique mais le clip reste nommé d'après le
    /// joueur : sans ça, Laura passerait de sa voix enregistrée à la synthèse dès
    /// qu'elle devient killer, moment pour lequel sa personnalité n'a pas de phrase.
    /// </summary>
    public static Announcement? FallbackFor(
        PlayerPersona persona,
        AnnounceMoment moment,
        string realName,
        Random? random = null) =>
        Default.Pick(moment, persona.SpokenName(realName), clipKey: persona.Key, random: random);

    /// <summary>Moments couverts par le repli générique, pour les outils de génération.</summary>
    public static PlayerPersona DefaultPersona() => Default;

    /// <summary>Les personnalités nommées, dans l'ordre d'écriture.</summary>
    public static IReadOnlyList<PlayerPersona> Named() => All;

    /// <summary>Minuscule sans accent, pour que « Stéphane » et « stephane » tombent au même endroit.</summary>
    private static string Normalize(string name)
    {
        var decomposed = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
