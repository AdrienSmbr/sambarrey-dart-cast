using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>Les fiches joueur, au niveau du DAO.</summary>
public class PlayerDaoTest : DatabaseTest
{
    [Fact]
    public void Un_joueur_insere_sans_identifiant_en_recoit_un_et_se_relit_a_l_identique()
    {
        var dao = new PlayerDao(Db);
        var player = new PlayerEntity { Name = "Éloïse", AvatarColorHex = "#FF2196F3", CreatedAt = 1_755_388_800_000L, TurnAnnouncement = "À toi" };

        var first = dao.InsertPlayer(player);
        var second = dao.InsertPlayer(player with { Name = "Adrien", TurnAnnouncement = null });

        Assert.Equal(1, first);
        Assert.Equal(2, second);
        Assert.Equal(player with { Id = first }, dao.GetPlayerById(first));
        Assert.Null(dao.GetPlayerById(second)?.TurnAnnouncement);
        Assert.Null(dao.GetPlayerById(99));
    }

    [Fact]
    public void Inserer_avec_un_identifiant_deja_pris_remplace_la_fiche()
    {
        var dao = new PlayerDao(Db);
        var id = dao.InsertPlayer(new PlayerEntity { Name = "Adrien" });

        var replaced = dao.InsertPlayer(new PlayerEntity { Id = id, Name = "Adri", AvatarColorHex = "#FF000000" });

        Assert.Equal(id, replaced);
        var player = Assert.Single(dao.GetAllPlayers());
        Assert.Equal(("Adri", "#FF000000"), (player.Name, player.AvatarColorHex));
    }

    [Fact]
    public void Un_nom_avec_apostrophe_ou_guillemets_passe_tel_quel()
    {
        var dao = new PlayerDao(Db);

        var id = dao.InsertPlayer(new PlayerEntity { Name = "L'as \"du\" 20; DROP TABLE players" });

        Assert.Equal("L'as \"du\" 20; DROP TABLE players", dao.GetPlayerById(id)?.Name);
    }
}
