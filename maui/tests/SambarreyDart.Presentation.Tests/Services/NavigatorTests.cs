using SambarreyDart.Presentation.Services;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.Presentation.Tests.Services;

public sealed class NavigatorTests
{
    private readonly Navigator _navigator = new();

    [Fact]
    public async Task Un_double_appui_n_empile_l_ecran_qu_une_fois()
    {
        await _navigator.GoToAsync(Routes.Training);
        await _navigator.GoToAsync(Routes.TrainingSession);
        await _navigator.GoToAsync(Routes.TrainingSession);

        await _navigator.GoBackAsync();

        Assert.Equal(Routes.Training, _navigator.Current.Route);
        Assert.True(_navigator.IsTabVisible);
    }

    [Fact]
    public async Task Le_bouton_retour_passe_par_l_ecran_qui_l_a_demande()
    {
        await _navigator.GoToAsync(Routes.Scoreboard);
        var asked = 0;
        _navigator.HandleBack(() =>
        {
            asked++;
            return Task.CompletedTask;
        });

        await _navigator.RequestBackAsync();

        Assert.Equal(1, asked);
        Assert.Equal(Routes.Scoreboard, _navigator.Current.Route);
    }

    [Fact]
    public async Task L_ecran_suivant_ne_garde_pas_la_reponse_du_precedent()
    {
        await _navigator.GoToAsync(Routes.Scoreboard);
        _navigator.HandleBack(() => throw new InvalidOperationException("écran fermé"));
        await _navigator.GoToAsync(Routes.Settings);
        await _navigator.GoToAsync(Routes.DevLab);

        await _navigator.RequestBackAsync();

        Assert.Equal(Routes.Settings, _navigator.Current.Route);
    }

    [Fact]
    public async Task La_sortie_de_secours_rouvre_l_accueil_a_neuf_meme_depuis_l_accueil()
    {
        var navigator = new Navigator();
        var before = navigator.Current.Key;
        navigator.GoHome();
        Assert.NotEqual(before, navigator.Current.Key);

        await navigator.GoToAsync(Routes.Scoreboard);
        navigator.GoHome();
        Assert.Equal(Routes.Setup, navigator.Current.Route);
        Assert.True(navigator.IsTabVisible);
    }
}
