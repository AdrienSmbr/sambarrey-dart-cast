using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Training;

/// <summary>Ce que l'écran montre d'une séance, relu une seule fois après chaque fléchette.</summary>
/// <param name="TurnDarts">Les trois cases de la volée, null pour une fléchette à venir. Vide quand
/// l'exercice ne se joue pas en volées (Autour de l'horloge).</param>
public sealed record DrillView(
    string Target,
    string Instruction,
    double ProgressPercent,
    IReadOnlyList<DrillStat> Stats,
    IReadOnlyList<string?> TurnDarts,
    int DartsRemaining);

/// <summary>Le bilan de fin, avant d'enregistrer.</summary>
public sealed record DrillSummary(string Headline, string Detail, IReadOnlyList<DrillStat> Stats);

/// <summary>
/// Une séance d'entraînement, du premier lancer au bilan. Les règles sont dans <see cref="DrillState"/>.
/// Un exemplaire par séance.
/// </summary>
public sealed class TrainingSessionViewModel(
    DartRepository repository,
    INavigationService navigation,
    IDialogService dialogs,
    Func<TrainingKind, DrillState>? createDrill = null) : ViewModelBase
{
    private readonly Func<TrainingKind, DrillState> _createDrill = createDrill ?? (kind => DrillState.CreateRandom(kind));

    private DrillState _drill = DrillState.CreateRandom(TrainingKind.SkillTest);
    private long _playerId;
    private bool _isLeaving;

    public string Title => _drill.Kind.Label();

    public string PlayerName { get; private set; } = "";

    public string? PlayerColorHex { get; private set; }

    public DrillView View { get; private set; } = new("", "", 0, [], [], DrillState.DartsPerTurn);

    /// <summary>Le bilan, une fois l'exercice terminé ; null pendant la séance.</summary>
    public DrillSummary? Summary { get; private set; }

    /// <summary>Un exercice absent ou inconnu retombe sur le test de niveau, le point de départ de l'entraînement.</summary>
    public override void ApplyParameters(IReadOnlyDictionary<string, object> parameters)
    {
        var kind = parameters.TryGetValue(Routes.Parameters.TrainingKind, out var value) && value is TrainingKind known
            ? known
            : TrainingKind.SkillTest;
        _playerId = parameters.TryGetValue(Routes.Parameters.PlayerId, out var id) && id is long playerId ? playerId : 0;
        _drill = _createDrill(kind);
        Refresh();
    }

    public override async Task OnAppearingAsync()
    {
        var player = await repository.GetPlayerByIdAsync(_playerId);
        PlayerName = player?.Name ?? "";
        PlayerColorHex = player?.AvatarColorHex;
        OnPropertyChanged(nameof(PlayerName));
    }

    public void RegisterThrow(int baseValue, int multiplier)
    {
        _drill.RegisterThrow(baseValue, multiplier);
        Refresh();
    }

    /// <summary>Solde la volée en ratés.</summary>
    public void RegisterMissedRest()
    {
        _drill.RegisterMissedRest();
        Refresh();
    }

    public void Undo()
    {
        _drill.Undo();
        Refresh();
    }

    public void Restart()
    {
        _drill.Reset();
        Refresh();
    }

    public async Task QuitAsync()
    {
        if (_isLeaving) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Quitter la séance ?",
            "La séance en cours ne sera pas enregistrée : une séance à moitié faite fausserait vos moyennes.",
            accept: "Quitter",
            cancel: "Continuer");
        if (!confirmed || _isLeaving) return;
        _isLeaving = true;
        await navigation.GoBackAsync();
    }

    /// <summary>
    /// Enregistre la séance terminée et revient à l'accueil de l'entraînement.
    ///
    /// Ouverture et clôture d'un seul geste : une séance à moitié saisie ne veut rien dire, autant ne
    /// l'écrire qu'une fois finie.
    /// </summary>
    public async Task SaveAsync()
    {
        // Un second appui pendant l'écriture enregistrerait la séance deux fois.
        if (_isLeaving || !_drill.IsFinished) return;
        _isLeaving = true;
        try
        {
            var sessionId = await repository.StartTrainingSessionAsync(_playerId, _drill.Kind);
            await repository.FinishTrainingSessionAsync(
                sessionId,
                score: _drill.FinalScore,
                // Les fléchettes de marque, pas le total : c'est avec elles que les points forment une moyenne juste.
                dartsThrown: _drill.ScoringDarts,
                pointsScored: _drill.PointsScored,
                hits: _drill.Hits,
                attempts: _drill.Attempts);
        }
        catch (Exception error)
        {
            _isLeaving = false;
            await dialogs.AlertAsync("Séance non enregistrée", $"L'enregistrement a échoué : {error.Message}");
            return;
        }

        await navigation.GoBackAsync();
    }

    private void Refresh()
    {
        if (_drill.IsFinished)
        {
            Summary = new DrillSummary(_drill.ResultHeadline, _drill.ResultDetail, _drill.SummaryStats);
        }
        else
        {
            Summary = null;
            View = new DrillView(
                _drill.TargetLabel,
                _drill.Instruction,
                _drill.Progress * 100,
                _drill.LiveStats,
                _drill.Kind == TrainingKind.AroundTheClock ? [] : TurnSlots(_drill.TurnDarts),
                _drill.DartsRemainingInTurn);
        }

        OnPropertyChanged(nameof(View));
    }

    private static string?[] TurnSlots(IReadOnlyList<string> darts)
    {
        var slots = new string?[DrillState.DartsPerTurn];
        for (var index = 0; index < darts.Count && index < slots.Length; index++) slots[index] = darts[index];
        return slots;
    }
}
