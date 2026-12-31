using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Tests.Support;
using SambarreyDart.Presentation.Training;

namespace SambarreyDart.Presentation.Tests.Training;

public sealed class TrainingViewModelTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly DartRepository _repository;
    private readonly RecordingNavigation _navigation = new();
    private readonly ScriptedDialogs _dialogs = new();

    public TrainingViewModelTests() => _repository = new DartRepository(_database);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Le_test_de_niveau_enregistre_donne_le_palier_et_la_ligne_d_historique()
    {
        var playerId = await _repository.InsertPlayerAsync("Camille", "#FFE91E63");
        var session = await OpenSessionAsync(TrainingKind.SkillTest, playerId);
        // Trente fléchettes : une sur trois dans le simple 20, une dans le triple. Puis cinq doubles sur vingt.
        for (var turn = 0; turn < 10; turn++)
        {
            session.RegisterThrow(20, 1);
            session.RegisterThrow(0, 1);
            session.RegisterThrow(10, 1);
        }

        for (var dart = 0; dart < 20; dart++) session.RegisterThrow(16, dart < 5 ? 2 : 1);
        Assert.Equal("30,0", session.Summary!.Headline);

        await Task.WhenAll(session.SaveAsync(), session.SaveAsync());
        Assert.Equal(1, _navigation.BackCount);

        var home = new TrainingViewModel(_repository, _navigation, _dialogs);
        await home.OnAppearingAsync();
        Assert.Null(home.State.Profile);
        await home.SelectPlayerAsync(playerId);

        var profile = home.State.Profile!;
        Assert.Equal("Amateur", profile.Skill!.Level);
        Assert.Equal(0.0, profile.Skill.NextPercent);
        Assert.Equal("Encore 16,0 de moyenne pour passer Joueur de club.", profile.Skill.NextText);
        Assert.Equal("Doubles touchés : 25 %", profile.Skill.Doubles);
        Assert.Equal("Travailler la marque", profile.Skill.FocusLabel);
        Assert.Equal("30,0 de moy.", Assert.Single(profile.Sessions).Summary);
        Assert.Equal([new DrillStat("Séances", "1")], profile.Records);

        await home.DeleteSessionAsync(profile.Sessions[0]);
        Assert.Empty(await _repository.GetTrainingSessionsAsync(playerId));
    }

    [Fact]
    public async Task Annuler_rend_la_flechette_et_l_horloge_n_a_pas_de_volee()
    {
        var session = await OpenSessionAsync(TrainingKind.Scoring20, 1);
        session.RegisterThrow(20, 3);
        Assert.Equal(["T20", null, null], session.View.TurnDarts);
        Assert.Equal(2, session.View.DartsRemaining);
        session.Undo();
        Assert.Equal([null, null, null], session.View.TurnDarts);
        session.RegisterThrow(20, 1);
        session.RegisterMissedRest();
        Assert.Equal(3, session.View.DartsRemaining);

        var clock = await OpenSessionAsync(TrainingKind.AroundTheClock, 1);
        clock.RegisterThrow(1, 1);
        Assert.Empty(clock.View.TurnDarts);
        Assert.Equal("2", clock.View.Target);
    }

    [Fact]
    public async Task Quitter_demande_confirmation_et_n_enregistre_rien()
    {
        var playerId = await _repository.InsertPlayerAsync("Camille", "#FFE91E63");
        var session = await OpenSessionAsync(TrainingKind.Bobs27, playerId);
        _dialogs.Confirms = false;
        await session.QuitAsync();
        Assert.Equal(0, _navigation.BackCount);

        _dialogs.Confirms = true;
        await session.QuitAsync();
        Assert.Equal(1, _navigation.BackCount);
        Assert.Equal(0, await _repository.GetTrainingSessionCountAsync(playerId));
    }

    [Fact]
    public async Task Lancer_un_exercice_transmet_le_joueur()
    {
        var playerId = await _repository.InsertPlayerAsync("Camille", "#FFE91E63");
        var home = new TrainingViewModel(_repository, _navigation, _dialogs);
        await home.OnAppearingAsync();
        await home.StartDrillAsync(TrainingKind.Checkout);
        Assert.Empty(_navigation.Opened);

        await home.SelectPlayerAsync(playerId);
        await home.StartDrillAsync(TrainingKind.Checkout);
        var (route, parameters) = Assert.Single(_navigation.Opened);
        Assert.Equal(Routes.TrainingSession, route);
        Assert.Equal(TrainingKind.Checkout, parameters![Routes.Parameters.TrainingKind]);
        Assert.Equal(playerId, parameters[Routes.Parameters.PlayerId]);
    }

    private async Task<TrainingSessionViewModel> OpenSessionAsync(TrainingKind kind, long playerId)
    {
        var session = new TrainingSessionViewModel(_repository, _navigation, _dialogs, drill => new DrillState(drill, () => 60));
        session.ApplyParameters(new Dictionary<string, object>
        {
            [Routes.Parameters.TrainingKind] = kind,
            [Routes.Parameters.PlayerId] = playerId,
        });
        await session.OnAppearingAsync();
        return session;
    }
}
