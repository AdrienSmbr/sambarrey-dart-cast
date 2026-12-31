using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Training;

/// <param name="IsLoaded">Faux tant que les joueurs n'ont jamais été lus.</param>
/// <param name="Profile">Le bilan du joueur choisi ; null sans joueur, ou le temps de le lire.</param>
public sealed record TrainingState(
    bool IsLoaded,
    IReadOnlyList<PlayerEntity> Players,
    long? SelectedPlayerId,
    TrainingProfile? Profile);

/// <summary>
/// L'accueil de l'entraînement : qui s'entraîne, où il en est, quoi travailler.
///
/// Vit aussi longtemps que l'app : le joueur choisi doit survivre à une séance et au changement d'onglet.
/// </summary>
public sealed class TrainingViewModel(
    DartRepository repository, INavigationService navigation, IDialogService dialogs) : ViewModelBase
{
    private TrainingState _state = new(false, [], null, null);
    private int _loadVersion;
    private bool _isVisible;

    public TrainingState State
    {
        get => _state;
        private set => SetProperty(ref _state, value);
    }

    public override Task OnAppearingAsync()
    {
        if (!_isVisible)
        {
            _isVisible = true;
            repository.Changed += OnDataChanged;
        }

        return LoadAsync();
    }

    public override Task OnDisappearingAsync()
    {
        _isVisible = false;
        repository.Changed -= OnDataChanged;
        return Task.CompletedTask;
    }

    public Task SelectPlayerAsync(long playerId)
    {
        if (State.SelectedPlayerId == playerId) return Task.CompletedTask;
        State = State with { SelectedPlayerId = playerId, Profile = null };
        return LoadAsync();
    }

    public Task StartDrillAsync(TrainingKind kind) =>
        State.SelectedPlayerId is { } playerId
            ? navigation.GoToAsync(Routes.TrainingSession, new Dictionary<string, object>
            {
                [Routes.Parameters.TrainingKind] = kind,
                [Routes.Parameters.PlayerId] = playerId,
            })
            : Task.CompletedTask;

    public async Task DeleteSessionAsync(SessionRow session)
    {
        var confirmed = await dialogs.ConfirmAsync(
            "Supprimer la séance ?",
            $"{session.Label}, {session.Date} : elle ne comptera plus dans le niveau ni dans les records.",
            accept: "Supprimer",
            isDestructive: true);
        if (confirmed) await repository.DeleteTrainingSessionAsync(session.Id);
    }

    private void OnDataChanged(object? sender, DataChangedEventArgs e)
    {
        if (e.Touches(DartTables.Players, DartTables.TrainingSessions)) _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        var players = await repository.GetAllPlayersAsync();
        if (version != _loadVersion) return;

        var player = players.FirstOrDefault(candidate => candidate.Id == State.SelectedPlayerId);
        // Les joueurs d'abord : l'écran est utilisable pendant que le bilan se lit.
        State = new TrainingState(true, players, player?.Id, player is null ? null : State.Profile);
        if (player is null) return;

        var profile = await LoadProfileAsync(player);
        // Un autre joueur a pu être choisi pendant la lecture : son bilan arrive de son côté.
        if (version == _loadVersion) State = State with { Profile = profile };
    }

    private async Task<TrainingProfile> LoadProfileAsync(PlayerEntity player)
    {
        var test = await repository.GetLatestSkillTestAsync(player.Id);
        var sessions = await repository.GetTrainingSessionsAsync(player.Id);
        var count = await repository.GetTrainingSessionCountAsync(player.Id);
        var average = await repository.GetTrainingBestAverageAsync(player.Id, TrainingKind.Scoring20);
        var bobs = await repository.GetTrainingBestScoreAsync(player.Id, TrainingKind.Bobs27);
        var clock = await repository.GetTrainingLowestScoreAsync(player.Id, TrainingKind.AroundTheClock);

        var records = new List<DrillStat>(4);
        if (average is { } bestAverage) records.Add(new DrillStat("Meilleure moyenne", FrenchNumber.Format(bestAverage, 1)));
        if (bobs is { } bestBobs) records.Add(new DrillStat("Record Bob's 27", $"{bestBobs}"));
        if (clock is { } fewestDarts) records.Add(new DrillStat("Horloge la plus rapide", $"{fewestDarts} fl."));
        records.Add(new DrillStat("Séances", $"{count}"));

        return new TrainingProfile(
            player, test is null ? null : SkillCard.From(test), records, sessions.Select(SessionRow.From).ToList());
    }
}
