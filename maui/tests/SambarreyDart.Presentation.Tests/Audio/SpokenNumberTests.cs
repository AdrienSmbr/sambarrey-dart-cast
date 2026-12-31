using System.Text.RegularExpressions;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

/// <summary>
/// Contrat entre le pavé, les clips et le script qui les génère.
///
/// L'app résout les clips par nom au moment du lancer : un nom qui ne correspond
/// à aucun fichier ne casse rien de visible, elle bascule silencieusement sur la
/// synthèse de l'appareil. Les fichiers eux-mêmes sont des ressources remplaçables,
/// vérifiées côté app ; ici on fige les noms attendus.
/// </summary>
public partial class SpokenNumberTests
{
    [GeneratedRegex("^voice_num_(en_)?(s|d|t)([1-9]|1[0-9]|20)$|^voice_num_(en_)?(bull|dbull|miss)$")]
    private static partial Regex ClipNamePattern();

    private static List<string> ClipNames(SpokenNumberLanguage language) =>
        SpokenNumber.AllThrows
            .Select(dart => SpokenNumber.ClipName(dart.BaseValue, dart.Multiplier, language))
            .ToList();

    [Fact]
    public void Chaque_saisie_possible_du_pave_a_son_propre_clip_dans_chaque_langue()
    {
        foreach (var language in SpokenNumberLanguageExtensions.All)
        {
            var names = ClipNames(language);

            // 20 chiffres x 3 multiplicateurs, plus bull, double bull et raté.
            Assert.Equal(63, names.Count);
            // Deux saisies différentes ne partagent pas un clip.
            Assert.Equal(63, names.Distinct().Count());
        }
    }

    [Fact]
    public void Chaque_saisie_a_un_nom_de_clip_bien_forme_dans_chaque_langue()
    {
        foreach (var language in SpokenNumberLanguageExtensions.All)
        {
            var expectedPrefix = language == SpokenNumberLanguage.English ? "voice_num_en_" : "voice_num_";

            foreach (var name in ClipNames(language))
            {
                Assert.Matches(ClipNamePattern(), name);
                Assert.StartsWith(expectedPrefix, name);
                // Un nom de ressource : minuscules, chiffres et tirets bas seulement.
                Assert.Matches("^[a-z0-9_]+$", name);
            }

            Assert.Matches("^[a-z0-9_]+$", SpokenNumber.TripleMissClipName(language));
        }
    }

    [Fact]
    public void Les_saisies_possibles_sont_dans_l_ordre_du_script_de_generation()
    {
        var throws = SpokenNumber.AllThrows;

        Assert.Equal((1, 1), throws[0]);
        Assert.Equal((1, 2), throws[1]);
        Assert.Equal((1, 3), throws[2]);
        Assert.Equal((20, 3), throws[59]);
        Assert.Equal((25, 1), throws[60]);
        Assert.Equal((25, 2), throws[61]);
        Assert.Equal((0, 1), throws[62]);
    }

    [Fact]
    public void Les_clips_francais_et_anglais_ne_se_marchent_jamais_dessus()
    {
        var french = ClipNames(SpokenNumberLanguage.French);
        var english = ClipNames(SpokenNumberLanguage.English);

        Assert.Empty(french.Intersect(english));
    }

    [Fact]
    public void Le_francais_est_le_defaut_implicite_du_reglage_comme_du_nom_de_fichier()
    {
        Assert.Equal(SpokenNumberLanguage.French, new GameAudioSettings().SpokenNumbersLanguage);
        Assert.Equal(
            SpokenNumber.ClipName(20, 1),
            SpokenNumber.ClipName(20, 1, SpokenNumberLanguage.French));
    }

    [Fact]
    public void Le_nom_suit_le_multiplicateur_un_double_n_est_jamais_pris_pour_un_simple()
    {
        Assert.Equal("voice_num_s20", SpokenNumber.ClipName(20, 1));
        Assert.Equal("voice_num_d20", SpokenNumber.ClipName(20, 2));
        Assert.Equal("voice_num_t20", SpokenNumber.ClipName(20, 3));
        Assert.NotEqual(SpokenNumber.ClipName(20, 2), SpokenNumber.ClipName(20, 3));

        Assert.Equal("voice_num_en_s20", SpokenNumber.ClipName(20, 1, SpokenNumberLanguage.English));
        Assert.Equal("voice_num_en_t20", SpokenNumber.ClipName(20, 3, SpokenNumberLanguage.English));
    }

    [Fact]
    public void Le_bull_le_double_bull_et_le_rate_sont_nommes_a_part_des_chiffres()
    {
        Assert.Equal("voice_num_bull", SpokenNumber.ClipName(25, 1));
        Assert.Equal("voice_num_dbull", SpokenNumber.ClipName(25, 2));
        // Le triple n'existe pas au bull : le pavé le ramène au double, et le
        // nom de clip doit suivre plutôt que de pointer un fichier inexistant.
        Assert.Equal("voice_num_dbull", SpokenNumber.ClipName(25, 3));
        Assert.Equal("voice_num_miss", SpokenNumber.ClipName(0, 1));
        // Un raté reste un raté, quel que soit le multiplicateur resté sélectionné.
        Assert.Equal("voice_num_miss", SpokenNumber.ClipName(0, 3));
        Assert.Equal("voice_num_en_dbull", SpokenNumber.ClipName(25, 2, SpokenNumberLanguage.English));
        Assert.Equal("voice_num_en_miss", SpokenNumber.ClipName(0, 1, SpokenNumberLanguage.English));
    }

    /// <summary>
    /// Le bouton qui solde la volée a son propre clip.
    ///
    /// Il vaut trois fléchettes : sans lui, l'appui sortait un « raté » seul,
    /// qui annonce une fléchette là où trois viennent d'être saisies.
    /// </summary>
    [Fact]
    public void La_volee_entiere_ratee_a_son_propre_clip_distinct_d_un_rate_seul()
    {
        Assert.Equal("voice_num_miss3", SpokenNumber.TripleMissClipName());
        Assert.Equal("voice_num_en_miss3", SpokenNumber.TripleMissClipName(SpokenNumberLanguage.English));
        // Le clip de la volée entière ne peut pas être celui d'un raté seul.
        Assert.NotEqual(SpokenNumber.ClipName(0, 1), SpokenNumber.TripleMissClipName());
        Assert.DoesNotContain(SpokenNumber.TripleMissClipName(), ClipNames(SpokenNumberLanguage.French));
        Assert.DoesNotContain(
            SpokenNumber.TripleMissClipName(SpokenNumberLanguage.English),
            ClipNames(SpokenNumberLanguage.English));
        Assert.Equal("trois merdes", SpokenNumber.TripleMissText);
    }

    [Fact]
    public void Le_repli_parle_dit_le_lancer_pas_sa_valeur_brute()
    {
        Assert.Equal("triple 20", SpokenNumber.Text(20, 3));
        Assert.Equal("double 5", SpokenNumber.Text(5, 2));
        Assert.Equal("12", SpokenNumber.Text(12, 1));
        Assert.Equal("double bull", SpokenNumber.Text(25, 2));
        Assert.Equal("bull", SpokenNumber.Text(25, 1));
        Assert.Equal("raté", SpokenNumber.Text(0, 1));
    }

    [Theory]
    [InlineData(SpokenNumberLanguage.French, "FRENCH")]
    [InlineData(SpokenNumberLanguage.English, "ENGLISH")]
    public void La_langue_fait_l_aller_retour_par_son_nom_stocke(SpokenNumberLanguage language, string stored)
    {
        Assert.Equal(stored, language.StorageName());
        Assert.Equal(language, SpokenNumberLanguageExtensions.ParseSpokenNumberLanguage(stored));
    }

    [Fact]
    public void Une_langue_inconnue_retombe_sur_le_francais()
    {
        Assert.Equal(SpokenNumberLanguage.French, SpokenNumberLanguageExtensions.ParseSpokenNumberLanguage(null));
        Assert.Equal(SpokenNumberLanguage.French, SpokenNumberLanguageExtensions.ParseSpokenNumberLanguage("ITALIAN"));
        Assert.Equal(Enum.GetValues<SpokenNumberLanguage>(), SpokenNumberLanguageExtensions.All);
    }
}
