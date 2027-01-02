using SambarreyDart.Data;
using SambarreyDart.Presentation.Players;
using SambarreyDart.Presentation.Tests.Setup;

namespace SambarreyDart.Presentation.Tests.Players;

public sealed class PlayerFormTests
{
    [Theory]
    [InlineData("jean-marc", "Jean-Marc")]
    [InlineData("  ÉLODIE   anne ", "Élodie Anne")]
    [InlineData("zoé", "Zoé")]
    [InlineData("a", "A")]
    [InlineData("L'Été", "L'Été")]
    [InlineData("l'été", "L'été")]
    [InlineData("D’ARTAGNAN", "D’Artagnan")]
    [InlineData("   ", "")]
    public void Capitalize_met_une_majuscule_a_chaque_partie(string typed, string expected) =>
        Assert.Equal(expected, PlayerNaming.Capitalize(typed));

    [Fact]
    public async Task Un_nom_deja_pris_avertit_sans_bloquer()
    {
        using var database = DartDatabase.OpenInMemory();
        var repository = new DartRepository(database);
        await repository.InsertPlayerAsync("Zoé", AvatarColors.All[0], null);
        var model = new PlayersViewModel(repository, new FakeDialogs());
        await model.OnAppearingAsync();

        model.OpenEdit(model.Players[0]);
        Assert.False(model.IsNameTaken); // sa propre fiche

        model.OpenNew();
        Assert.False(model.IsNameTaken);
        model.Form!.Name = " zoé ";
        Assert.True(model.IsNameTaken);
        await model.SaveAsync();
        await Eventually.True(() => model.Players.Count == 2);
    }

    [Fact]
    public async Task Creer_modifier_puis_supprimer_un_joueur()
    {
        using var database = DartDatabase.OpenInMemory();
        var dialogs = new FakeDialogs();
        var model = new PlayersViewModel(new DartRepository(database), dialogs);
        await model.OnAppearingAsync();

        model.OpenNew();
        await model.SaveAsync();
        Assert.NotNull(model.Form); // sans nom, rien n'est enregistré

        model.Form!.Name = "marie-lou";
        model.Form.Announcement = "  ";
        await model.SaveAsync();
        await Eventually.True(() => model.Players.Count == 1);
        Assert.Null(model.Form);
        Assert.Equal("Marie-Lou", model.Players[0].Name);
        Assert.Null(model.Players[0].TurnAnnouncement);

        model.OpenEdit(model.Players[0]);
        model.Form!.Announcement = " Place à la reine ";
        await model.SaveAsync();
        await Eventually.True(() => model.Players[0].TurnAnnouncement == "Place à la reine");

        dialogs.Answer = false;
        await model.DeleteAsync(model.Players[0]);
        Assert.Single(model.Players);

        dialogs.Answer = true;
        await model.DeleteAsync(model.Players[0]);
        await Eventually.True(() => model.Players.Count == 0);
    }
}
