using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Tests.Settings;

public class InMemoryKeyValueStoreTests
{
    [Fact]
    public void Une_cle_absente_rend_la_valeur_par_defaut()
    {
        var store = new InMemoryKeyValueStore();

        Assert.False(store.ContainsKey("absente"));
        Assert.Null(store.GetString("absente"));
        Assert.Equal("repli", store.GetString("absente", "repli"));
        Assert.True(store.GetBool("absente", true));
        Assert.Equal(7, store.GetInt("absente", 7));
        Assert.Equal(0.5, store.GetDouble("absente", 0.5));
    }

    [Fact]
    public void Chaque_type_se_relit_tel_qu_il_a_ete_ecrit()
    {
        var store = new InMemoryKeyValueStore();

        store.SetString("texte", "bonjour");
        store.SetBool("oui", true);
        store.SetInt("entier", 42);
        store.SetDouble("reel", 0.25);

        Assert.Equal("bonjour", store.GetString("texte"));
        Assert.True(store.GetBool("oui", false));
        Assert.Equal(42, store.GetInt("entier", 0));
        Assert.Equal(0.25, store.GetDouble("reel", 0));
        Assert.True(store.ContainsKey("texte"));
    }

    [Fact]
    public void Effacer_ou_ecrire_null_retire_la_cle()
    {
        var store = new InMemoryKeyValueStore();
        store.SetString("a", "x");
        store.SetInt("b", 1);

        store.SetString("a", null);
        store.Remove("b");

        Assert.False(store.ContainsKey("a"));
        Assert.False(store.ContainsKey("b"));
    }

    [Fact]
    public void Une_valeur_relue_sous_un_autre_type_rend_le_defaut()
    {
        var store = new InMemoryKeyValueStore();
        store.SetString("volume", "fort");

        Assert.Equal(1.0, store.GetDouble("volume", 1.0));
        Assert.False(store.GetBool("volume", false));
    }
}
