using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>
/// Les familles de modes utilisées par la requête du classement.
///
/// Ajouter un mode à <c>GameType</c> sans l'ajouter ici ne casse rien : la partie
/// compte dans le total général et disparaît de tous les détails, si bien que le
/// total ne correspond plus à la somme de ses lignes. C'est arrivé avec le
/// Killer duo, et ça ne s'est vu qu'en additionnant à la main.
/// </summary>
public class StatModeFamiliesTest
{
    private static readonly IReadOnlyList<GameType> AllModes = Enum.GetValues<GameType>();

    private static readonly IReadOnlySet<string> X01 = NamesIn(StatModeFamilies.X01Types);
    private static readonly IReadOnlySet<string> Cricket = NamesIn(StatModeFamilies.CricketTypes);
    private static readonly IReadOnlySet<string> Killer = NamesIn(StatModeFamilies.KillerTypes);
    private static readonly IReadOnlySet<string> Teams = NamesIn(StatModeFamilies.TeamTypes);

    private static HashSet<string> NamesIn(string constant) =>
        constant.Split(',').Select(it => it.Trim().Trim('\'')).ToHashSet();

    private static HashSet<string> NamesWhere(Func<GameType, bool> predicate) =>
        AllModes.Where(predicate).Select(it => it.StorageName()).ToHashSet();

    [Fact]
    public void Chaque_mode_de_jeu_appartient_a_exactement_une_famille()
    {
        foreach (var mode in AllModes)
        {
            var name = mode.StorageName();
            var families = new[] { X01, Cricket, Killer }.Count(family => family.Contains(name));
            Assert.True(
                families == 1,
                $"{name} doit appartenir à exactement une famille (X01, Cricket ou Killer)");
        }
    }

    [Fact]
    public void Les_familles_nomment_de_vrais_modes_et_seulement_ceux_la()
    {
        var known = NamesWhere(_ => true);
        foreach (var name in X01.Concat(Cricket).Concat(Killer).Concat(Teams))
        {
            Assert.True(known.Contains(name), $"{name} n'est pas un GameType");
        }
    }

    /// <summary>Le détail « duo » doit couvrir tous les modes qui se jouent en équipes.</summary>
    [Fact]
    public void La_famille_des_equipes_correspond_aux_modes_reellement_joues_en_equipes()
    {
        Assert.Equal(NamesWhere(it => it.IsTeamMode()), Teams);
    }

    /// <summary>Chaque famille correspond au prédicat du même nom sur <c>GameType</c>.</summary>
    [Fact]
    public void Chaque_famille_correspond_a_son_predicat()
    {
        Assert.Equal(NamesWhere(it => it.IsX01()), X01);
        Assert.Equal(NamesWhere(it => it.IsCricket()), Cricket);
        Assert.Equal(NamesWhere(it => it.IsKiller()), Killer);
    }
}
