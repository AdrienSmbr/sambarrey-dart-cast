using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Setup;

/// <summary>Une partie en cours, telle qu'on la propose à la reprise.</summary>
public sealed record ResumableMatch(long Id, string Title, string Detail);

/// <summary>Fenêtre ouverte au-dessus de l'écran.</summary>
public enum SetupDialog { None, Configuration, Order, Teams, Resume }

/// <summary>Étapes de la préparation sur téléphone.</summary>
public enum SetupStep { Players, Game, Rules }

/// <summary>
/// Écran « Nouvelle partie », le premier affiché. Il ne touche à la base qu'après son premier rendu, et
/// garde ses données et ses choix quand on passe par un autre onglet.
/// </summary>
public sealed class SetupViewModel
{
    private readonly Func<DartRepository> _openRepository;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogs;
    private readonly ICastScoreboard _cast;

    private DartRepository? _repository;
    private Dictionary<long, PlayerEntity> _playersById = [];
    private int _refreshVersion;
    private bool _isVisible;
    private bool _isStale = true;
    private bool _isStarting;

    /// <summary>La fenêtre d'ordre ou d'équipes s'ouvre depuis la configuration (tablette) ou l'écran (téléphone).</summary>
    private SetupDialog _dialogBehind;

    /// <param name="openRepository">Ouvre la base : appelé une seule fois, hors du thread d'affichage.</param>
    public SetupViewModel(
        Func<DartRepository> openRepository,
        INavigationService navigation,
        IDialogService dialogs,
        ICastScoreboard cast,
        IDeviceInfoProvider device,
        FirstLaunch firstLaunch)
    {
        _openRepository = openRepository;
        _navigation = navigation;
        _dialogs = dialogs;
        _cast = cast;
        IsPhone = DeviceProfiles.Of(device).IsPhone();
        FirstLaunch = firstLaunch;
        cast.Changed += Notify;
        firstLaunch.Changed += Notify;
    }

    /// <summary>Peut être levé hors du thread d'affichage.</summary>
    public event Action? Changed;

    public FirstLaunch FirstLaunch { get; }

    public GameSetupState Setup { get; private set; } = new();

    public bool IsPhone { get; }

    public bool IsLoaded { get; private set; }

    public IReadOnlyList<PlayerEntity> Players { get; private set; } = [];

    public IReadOnlyList<ResumableMatch> Matches { get; private set; } = [];

    public SetupDialog Dialog { get; private set; }

    public SetupStep Step { get; private set; }

    /// <summary>
    /// Vrai quand il manque la télé : un téléphone sert de télécommande et n'affiche jamais les scores,
    /// une partie lancée sans télé serait jouée à l'aveugle.
    /// </summary>
    public bool IsCastMissing => IsPhone && !_cast.IsConnected;

    public bool HasSelection => Setup.SelectedIds.Count > 0;

    public bool CanStart => HasSelection && !IsCastMissing;

    /// <summary>Joueurs retenus, dans l'ordre de passage.</summary>
    public IReadOnlyList<PlayerEntity> OrderedPlayers => Setup.OrderedPlayers(_playersById);

    public IReadOnlyList<TeamLineup> Lineups => Setup.Lineups(_playersById);

    /// <summary>L'ordre de passage en une ligne ; en duo, les équipes dans leur ordre.</summary>
    public string OrderSummary => Setup.GameType.IsTeamMode()
        ? string.Join("  •  ", Lineups.Select(lineup =>
            $"Éq. {lineup.TeamNumber} : {(lineup.Members.Count == 0 ? "vide" : Names(lineup.Members))}"))
        : Names(OrderedPlayers);

    // ------------------------------------------------------ CYCLE DE VIE

    /// <summary>À appeler après le premier rendu de la page.</summary>
    public async Task OnAppearingAsync()
    {
        _isVisible = true;
        if (_repository is null)
        {
            var repository = await Task.Run(_openRepository);
            if (_repository is null)
            {
                _repository = repository;
                repository.Changed += OnDataChanged;
            }
        }
        if (_isStale) await RefreshAsync();
    }

    public void OnDisappearing()
    {
        _isVisible = false;
        Dialog = SetupDialog.None;
        _dialogBehind = SetupDialog.None;
    }

    // ------------------------------------------------------------- CHOIX

    /// <summary>Modifie les réglages puis rafraîchit l'écran.</summary>
    public void Update(Action<GameSetupState> change)
    {
        change(Setup);
        Notify();
    }

    public void GoToStep(SetupStep step)
    {
        // Aucun joueur retenu : les étapes suivantes n'auraient rien à régler.
        if (step != SetupStep.Players && !HasSelection) return;
        Step = step;
        Notify();
    }

    public void OpenConfiguration()
    {
        if (!CanStart) return;
        Dialog = SetupDialog.Configuration;
        Notify();
    }

    /// <summary>La liste des parties en cours.</summary>
    public void OpenResume()
    {
        if (Matches.Count == 0) return;
        Dialog = SetupDialog.Resume;
        Notify();
    }

    /// <summary>Ordre des joueurs, ou composition des équipes en duo : l'un remplace l'autre.</summary>
    public void OpenOrder()
    {
        _dialogBehind = Dialog;
        Dialog = Setup.GameType.IsTeamMode() ? SetupDialog.Teams : SetupDialog.Order;
        Notify();
    }

    public void CloseDialog()
    {
        Dialog = _dialogBehind;
        _dialogBehind = SetupDialog.None;
        Notify();
    }

    // ----------------------------------------------------------- PARTIES

    public async Task StartAsync()
    {
        if (!CanStart || _isStarting || _repository is null) return;
        _isStarting = true;
        try
        {
            var type = Setup.GameType;
            var matchId = await _repository.CreateMatchAsync(
                type,
                Setup.StartingScore,
                Setup.DoubleOut,
                Setup.PlayOrder(_playersById),
                type.IsTeamMode() ? new Dictionary<long, int>(Setup.TeamByPlayerId) : null);
            await OpenMatchAsync(matchId);

            // La partie suivante repart d'une page blanche.
            Setup = new GameSetupState();
            Step = SetupStep.Players;
        }
        finally
        {
            _isStarting = false;
        }
    }

    public Task ResumeAsync(ResumableMatch match) => IsCastMissing ? Task.CompletedTask : OpenMatchAsync(match.Id);

    public async Task DeleteAsync(ResumableMatch match)
    {
        if (_repository is null) return;
        var confirmed = await _dialogs.ConfirmAsync(
            "Supprimer la partie ?",
            $"{match.Title}, {match.Detail}. Tous ses lancers seront effacés.",
            "Supprimer",
            isDestructive: true);
        if (confirmed) await _repository.DeleteMatchAsync(match.Id);
    }

    // --------------------------------------------------- PREMIER LANCEMENT

    public async Task CreateFoundPlayersAsync()
    {
        if (_repository is null) return;
        await FirstLaunch.CreatePlayersAsync(_repository);
        await RefreshAsync();
    }

    public Task GoToPlayersAsync() => _navigation.GoToAsync(Routes.Players);

    // ----------------------------------------------------------- INTERNE

    private Task OpenMatchAsync(long matchId) =>
        _navigation.GoToAsync(Routes.Scoreboard, new Dictionary<string, object> { [Routes.Parameters.MatchId] = matchId });

    private void OnDataChanged(object? sender, DataChangedEventArgs e)
    {
        if (!e.Touches(DartTables.Players, DartTables.Matches, DartTables.MatchPlayers, DartTables.Throws)) return;
        _isStale = true;
        // Pendant la création des joueurs du premier lancement, une seule relecture suffit, à la fin.
        if (_isVisible && FirstLaunch.Step != FirstLaunchStep.Creating) _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_repository is not { } repository) return;
        var version = ++_refreshVersion;
        _isStale = false;

        var players = await repository.GetAllPlayersAsync();
        var matches = await repository.GetInProgressMatchesAsync();
        var ids = matches.Select(match => match.Id).ToList();
        var lineups = await repository.GetMatchPlayersByMatchAsync(ids);
        var turns = await repository.GetLastTurnByMatchAsync(ids);
        // Une lecture plus récente est partie entre-temps : c'est elle qui fait foi.
        if (version != _refreshVersion) return;

        Players = players;
        _playersById = players.ToDictionary(player => player.Id);
        Setup.KeepOnly(_playersById);
        if (!HasSelection)
        {
            Step = SetupStep.Players;
            if (Dialog != SetupDialog.Resume) Dialog = SetupDialog.None;
            _dialogBehind = SetupDialog.None;
        }
        Matches = matches.Select(match => new ResumableMatch(
            match.Id,
            GameSetupState.LabelOf(match.GameType, match.StartingScore),
            Detail(
                lineups.TryGetValue(match.Id, out var lineup)
                    ? lineup.Select(entry => _playersById.GetValueOrDefault(entry.PlayerId)).OfType<PlayerEntity>()
                    : [],
                turns.TryGetValue(match.Id, out var turn) ? turn : 1))).ToList();
        if (Dialog == SetupDialog.Resume && Matches.Count == 0) Dialog = SetupDialog.None;
        IsLoaded = true;
        Notify();
        FirstLaunch.OnPlayersLoaded(players.Count);
    }

    private static string Detail(IEnumerable<PlayerEntity> players, int turn) => $"Tour {turn} · {Names(players)}";

    private static string Names(IEnumerable<PlayerEntity> players) => string.Join(", ", players.Select(player => player.Name));

    private void Notify() => Changed?.Invoke();
}
