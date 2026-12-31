using SambarreyDart.Presentation.Input;

namespace SambarreyDart.Presentation.Tests.Input;

/// <summary>
/// Le libellé du bouton qui solde la volée en ratés.
///
/// Il change de mot selon les fléchettes restantes : « merde » pour la volée
/// entière, invariable, et « raté » pour ce qu'il en reste, qui lui s'accorde.
/// Rien ne casse si on se trompe (le bouton fait la même chose), mais c'est le
/// seul texte du pavé que tout le monde lit à chaque volée ratée.
/// </summary>
public class NumpadLabelTests
{
    /// <summary>« 3 merde » au singulier : c'est l'expression de la table, pas un compte.</summary>
    [Fact]
    public void Une_volee_entiere_se_jette_en_merde_au_singulier()
    {
        Assert.Equal(3, NumpadLabel.DartsPerTurn);
        Assert.Equal("3 MERDE", NumpadLabel.TripleMissLabel(NumpadLabel.DartsPerTurn));
    }

    [Fact]
    public void Une_volee_entamee_n_a_plus_que_des_rates()
    {
        Assert.Equal("2 RATÉS", NumpadLabel.TripleMissLabel(2));
        Assert.Equal("1 RATÉ", NumpadLabel.TripleMissLabel(1));
    }

    /// <summary>Le compteur vient d'une soustraction : il ne doit jamais sortir du cadran.</summary>
    [Fact]
    public void Un_compte_hors_bornes_retombe_dans_la_volee()
    {
        Assert.Equal("1 RATÉ", NumpadLabel.TripleMissLabel(0));
        Assert.Equal("1 RATÉ", NumpadLabel.TripleMissLabel(-2));
        Assert.Equal("3 MERDE", NumpadLabel.TripleMissLabel(9));
    }

    [Fact]
    public void Le_pave_va_de_20_a_1_en_quatre_rangees_de_cinq()
    {
        Assert.Equal(4, NumpadLabel.Rows.Count);
        Assert.All(NumpadLabel.Rows, row => Assert.Equal(5, row.Count));
        Assert.Equal(Enumerable.Range(1, 20).Reverse(), NumpadLabel.Rows.SelectMany(row => row));
    }

    [Fact]
    public void Le_triple_n_existe_pas_au_bull()
    {
        Assert.Equal(1, NumpadLabel.BullMultiplier(1));
        Assert.Equal(2, NumpadLabel.BullMultiplier(2));
        Assert.Equal(2, NumpadLabel.BullMultiplier(3));
    }

    [Fact]
    public void Les_libelles_retrecissent_sur_un_ecran_etroit()
    {
        Assert.Equal("BULL (25)", NumpadLabel.BullLabel(compact: false));
        Assert.Equal("BULL", NumpadLabel.BullLabel(compact: true));
        Assert.Equal("RATÉ (0)", NumpadLabel.MissLabel(compact: false));
        Assert.Equal("RATÉ", NumpadLabel.MissLabel(compact: true));
        Assert.Equal("Annuler le dernier lancer", NumpadLabel.UndoLabel(compact: false));
        Assert.Equal("Annuler", NumpadLabel.UndoLabel(compact: true));
    }

    [Fact]
    public void Le_multiplicateur_s_ecrit_en_court()
    {
        Assert.Equal("×1", NumpadLabel.MultiplierLabel(1));
        Assert.Equal("×2", NumpadLabel.MultiplierLabel(2));
        Assert.Equal("×3", NumpadLabel.MultiplierLabel(3));
    }
}
