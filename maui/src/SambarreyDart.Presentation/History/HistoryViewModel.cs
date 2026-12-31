using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Common;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Setup;

namespace SambarreyDart.Presentation.History;

/// <summary>
/// La liste des parties. Singleton : l'écran retrouve aussitôt la dernière liste et ses filtres, puis se
/// rafraîchit si la base a changé. Seul le début de la liste est dessiné, la suite vient à la demande.
/// </summary>
public sealed class HistoryViewModel : ViewModelBase, IDisposable
{
    public const int PageSize = 30;
    public const int TurnPageSize = 40;

    private readonly DartRepository _repository;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogs;
    private readonly SnapshotRefresher _refresher;

    /// <summary>Protège les filtres et les données : le chargement publie depuis un autre fil.</summary>
    private readonly object _gate = new();

    private IReadOnlyList<HistoryRow> _all = [];
    private IReadOnlyList<PlayerEntity> _players = [];
    private bool _isLoaded;
    private HistoryFilter _filter;
    private long? _firstId;
    private long? _secondId;
    private int _shown = PageSize;

    private HistoryState _state = HistoryState.Empty;
    private HistoryRow? _selected;
    private MatchDetail? _detail;
    private int _shownTurns;
    private bool _isDeleting;

    public HistoryViewModel(DartRepository repository, INavigationService navigation, IDialogService dialogs)
    {
        _repository = repository;
        _navigation = navigation;
        _dialogs = dialogs;
        // Les lancers n'apparaissent pas dans la liste : ils ne la rafraîchissent pas.
        _refresher = new SnapshotRefresher(
            repository, [DartTables.Players, DartTables.Matches, DartTables.MatchPlayers], LoadAsync);
    }

    public HistoryState State
    {
        get => _state;
        private set => SetProperty(ref _state, value);
    }

    /// <summary>La partie dont la fenêtre de détail est ouverte.</summary>
    public HistoryRow? Selected
    {
        get => _selected;
        private set => SetProperty(ref _selected, value);
    }

    /// <summary>Son détail, null le temps de le lire.</summary>
    public MatchDetail? Detail
    {
        get => _detail;
        private set => SetProperty(ref _detail, value);
    }

    /// <summary>Nombre de volées dessinées dans le détail.</summary>
    public int ShownTurns
    {
        get => _shownTurns;
        private set => SetProperty(ref _shownTurns, value);
    }

    public override Task OnAppearingAsync() => _refresher.ShowAsync();

    public override Task OnDisappearingAsync()
    {
        _refresher.Hide();
        CloseDetail();
        lock (_gate)
        {
            // Une liste dépliée jusqu'au bout ralentirait la prochaine ouverture.
            _shown = PageSize;
            Publish();
        }

        return Task.CompletedTask;
    }

    public void Dispose() => _refresher.Dispose();

    // -------------------------------------------------------------- FILTRES

    public void SetFilter(HistoryFilter filter) => Update(() => _filter = filter);

    public void SetFirst(long? playerId) => Update(() => _firstId = playerId);

    public void SetSecond(long? playerId) => Update(() => _secondId = playerId);

    public void ClearPlayers() => Update(() => _firstId = _secondId = null);

    public void ShowMore()
    {
        lock (_gate)
        {
            _shown += PageSize;
            Publish();
        }
    }

    private void Update(Action change)
    {
        lock (_gate)
        {
            change();
            _shown = PageSize;
            Publish();
        }
    }

    // --------------------------------------------------------------- DÉTAIL

    public async Task OpenDetailAsync(HistoryRow row)
    {
        Detail = null;
        ShownTurns = TurnPageSize;
        Selected = row;

        var throws = await _repository.GetMatchThrowsAsync(row.Id);
        var players = _players;
        var detail = await Task.Run(() => MatchDetail.Build(row.Match, row.Players, players, throws));

        // Fermé ou remplacé par une autre partie pendant la lecture : ce résultat n'intéresse plus personne.
        if (ReferenceEquals(Selected, row)) Detail = detail;
    }

    public void CloseDetail()
    {
        Selected = null;
        Detail = null;
    }

    public void ShowMoreTurns() => ShownTurns += TurnPageSize;

    // -------------------------------------------------------------- ACTIONS

    public Task ResumeAsync(HistoryRow row) => _navigation.GoToAsync(
        Routes.Scoreboard, new Dictionary<string, object> { [Routes.Parameters.MatchId] = row.Id });

    public async Task DeleteAsync(HistoryRow row)
    {
        if (_isDeleting) return;
        _isDeleting = true;
        try
        {
            var message = $"{row.Game}, {row.Date}.\nSes lancers seront effacés et ne compteront plus dans les "
                + "statistiques. Cette action est définitive.";
            if (!await _dialogs.ConfirmAsync("Supprimer cette partie ?", message, "Supprimer", isDestructive: true)) return;

            await _repository.DeleteMatchAsync(row.Id);
            if (Selected?.Id == row.Id) CloseDetail();
            _dialogs.Toast("Partie supprimée.");
        }
        finally
        {
            _isDeleting = false;
        }
    }

    // ----------------------------------------------------------- CHARGEMENT

    private async Task LoadAsync()
    {
        var players = await _repository.GetAllPlayersAsync().ConfigureAwait(false);
        var matches = await _repository.GetAllMatchesAsync().ConfigureAwait(false);
        var playersByMatch = await _repository
            .GetMatchPlayersByMatchAsync(matches.Select(match => match.Id).ToList()).ConfigureAwait(false);

        var playersById = players.ToDictionary(player => player.Id);
        var rows = matches
            .Select(match => BuildRow(match, playersByMatch.GetValueOrDefault(match.Id) ?? [], playersById))
            .ToList();

        lock (_gate)
        {
            _players = players;
            _all = rows;
            _isLoaded = true;
            Publish();
        }
    }

    private static HistoryRow BuildRow(
        MatchEntity match, IReadOnlyList<MatchPlayerEntity> entries, Dictionary<long, PlayerEntity> playersById)
    {
        var names = new List<string>(entries.Count);
        var winners = new List<string>();
        foreach (var entry in entries)
        {
            if (!playersById.TryGetValue(entry.PlayerId, out var player)) continue;
            names.Add(player.Name);
            if (entry.IsWinner) winners.Add(player.Name);
        }

        if (winners.Count == 0 && match.WinnerPlayerId is { } id && playersById.TryGetValue(id, out var winner))
        {
            winners.Add(winner.Name);
        }

        return new HistoryRow
        {
            Match = match,
            Players = entries,
            Game = GameSetupState.LabelOf(match.GameType, match.StartingScore),
            Date = FrenchDateFormat.HistoryCard(match.CreatedAt),
            IsCompleted = match.Status == MatchStatus.Completed,
            PlayerNames = string.Join(", ", names),
            WinnerNames = winners.Count == 0 ? null : FrenchText.Join(winners),
        };
    }

    /// <summary>Recalcule ce que montre l'écran. À appeler sous le verrou.</summary>
    private void Publish()
    {
        var first = Find(_firstId);
        var second = Find(_secondId);
        IReadOnlyList<HistoryRow> rows = _all;
        HeadToHead? headToHead = null;

        // Le comparateur ne filtre qu'une fois les deux joueurs choisis, et différents.
        if (first is not null && second is not null && first.Id != second.Id)
        {
            rows = rows.Where(row => Played(row, first.Id) && Played(row, second.Id)).ToList();
            headToHead = HeadToHead.Compute(first, second, rows);
        }

        // Le bilan direct porte sur toutes leurs parties, quel que soit l'état affiché.
        if (_filter != HistoryFilter.All)
        {
            var completed = _filter == HistoryFilter.Completed;
            rows = rows.Where(row => row.IsCompleted == completed).ToList();
        }

        State = new HistoryState
        {
            IsLoaded = _isLoaded,
            Players = _players,
            Filter = _filter,
            First = first,
            Second = second,
            HeadToHead = headToHead,
            Total = rows.Count,
            Rows = rows.Count <= _shown ? rows : rows.Take(_shown).ToList(),
        };
    }

    private PlayerEntity? Find(long? playerId)
    {
        if (playerId is null) return null;
        foreach (var player in _players)
        {
            if (player.Id == playerId) return player;
        }

        return null;
    }

    private static bool Played(HistoryRow row, long playerId)
    {
        foreach (var entry in row.Players)
        {
            if (entry.PlayerId == playerId) return true;
        }

        return false;
    }
}
