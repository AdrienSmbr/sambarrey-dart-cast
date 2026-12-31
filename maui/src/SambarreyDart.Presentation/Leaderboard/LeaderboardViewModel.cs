using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Leaderboard;

public enum LeaderboardTab
{
    Podium,
    ByMode,

    /// <summary>L'ancien classement en ligne, d'avant la reprise sur iPad.</summary>
    Archive,
}

/// <summary>Où en est la récupération de l'ancien classement en ligne.</summary>
public enum ArchiveSearch { Idle, Searching, Unreachable }

/// <summary>Un joueur classé, textes prêts à afficher.</summary>
public sealed record LeaderboardRow
{
    public required int Position { get; init; }
    public required long PlayerId { get; init; }
    public required string Name { get; init; }
    public required string ColorHex { get; init; }
    public required string Wins { get; init; }
    public required string Games { get; init; }

    /// <summary>« 12 V · 30 parties ».</summary>
    public required string Summary { get; init; }

    public required string Points { get; init; }

    /// <summary>Détail par mode, dans l'ordre de <see cref="LeaderboardViewModel.ModeColumns"/>.</summary>
    public required IReadOnlyList<string> ModeValues { get; init; }
}

/// <summary>Une ligne de l'archive : volontairement un autre type que le classement local.</summary>
public sealed record ArchivedRow(int Position, string Name, string ColorHex, IReadOnlyList<string> Values);

public sealed record LeaderboardState
{
    public static LeaderboardState Empty { get; } = new();

    /// <summary>Faux tant que la base n'a pas été lue une première fois.</summary>
    public bool IsLoaded { get; init; }

    public IReadOnlyList<LeaderboardRow> Podium { get; init; } = [];
    public IReadOnlyList<LeaderboardRow> Others { get; init; } = [];
    public IReadOnlyList<LeaderboardRow> Ranked { get; init; } = [];

    /// <summary>« Jamais joué : … », ou null.</summary>
    public string? NeverPlayed { get; init; }
}

/// <summary>
/// Le classement. Singleton : l'écran retrouve aussitôt le dernier résultat, et la requête, lente sur
/// l'iPad, n'est refaite que si les parties ont changé et que l'écran est visible.
/// </summary>
public sealed class LeaderboardViewModel : ViewModelBase, IDisposable
{
    private readonly DartRepository _repository;
    private readonly ArchivedLeaderboard _archive;
    private readonly Func<ILeaderboardPublisher>? _online;
    private readonly SnapshotRefresher _refresher;

    private Data _data = new([], new Dictionary<long, IReadOnlyList<PlayerNumberHits>>());
    private LeaderboardState _state = LeaderboardState.Empty;
    private LeaderboardTab? _tab;
    private ArchiveSearch _archiveSearch;
    private PlayerSheet? _sheet;
    private PlayerSheetTab _sheetTab;
    private IReadOnlyList<ArchivedRow> _archivedRows = [];
    private string? _archivedDate;

    /// <param name="online">Le classement en ligne, d'où l'ancien classement est récupéré s'il manque.</param>
    public LeaderboardViewModel(DartRepository repository, ArchivedLeaderboard archive, Func<ILeaderboardPublisher>? online = null)
    {
        _online = online;
        _repository = repository;
        _archive = archive;
        _refresher = new SnapshotRefresher(repository, DartRepository.StatisticsTables, LoadAsync);
        _archive.Changed += OnArchiveChanged;
        BuildArchive();
    }

    public static IReadOnlyList<string> ModeColumns { get; } = ["Parties", "301 / 501", "Cricket", "Killer", "Duo", "Ratio"];

    public static IReadOnlyList<string> ArchiveColumns { get; } =
        ["Parties", "Victoires", "2es places", "3es places", "Points", "Moy. volée"];

    public LeaderboardState State
    {
        get => _state;
        private set => SetProperty(ref _state, value);
    }

    /// <summary>
    /// Onglet choisi. Sans choix, l'ancien classement s'affiche tant qu'aucune partie n'a été terminée ici :
    /// un podium vide n'apprendrait rien. Retombe sur le podium si l'archive a disparu entre-temps.
    /// </summary>
    public LeaderboardTab Tab => _tab switch
    {
        LeaderboardTab.Archive or null when !HasArchive => LeaderboardTab.Podium,
        null => State is { IsLoaded: true, Ranked.Count: 0 } ? LeaderboardTab.Archive : LeaderboardTab.Podium,
        { } chosen => chosen,
    };

    public ArchiveSearch ArchiveSearch
    {
        get => _archiveSearch;
        private set => SetProperty(ref _archiveSearch, value);
    }

    public PlayerSheet? Sheet
    {
        get => _sheet;
        private set => SetProperty(ref _sheet, value);
    }

    public PlayerSheetTab SheetTab
    {
        get => _sheetTab;
        set => SetProperty(ref _sheetTab, value);
    }

    public IReadOnlyList<ArchivedRow> ArchivedRows => _archivedRows;

    /// <summary>« 5 septembre 2026 », ou null si la date est inconnue.</summary>
    public string? ArchivedDate => _archivedDate;

    public bool HasArchive => _archive.IsVisible && _archivedRows.Count > 0;

    public override async Task OnAppearingAsync()
    {
        await _refresher.ShowAsync();
        await RecoverArchiveAsync();
    }

    /// <summary>Récupère l'ancien classement en ligne s'il manque, par exemple après un premier lancement hors ligne.</summary>
    public async Task RecoverArchiveAsync()
    {
        if (_online is null || ArchiveSearch == ArchiveSearch.Searching || !_archive.IsMissing) return;
        ArchiveSearch = ArchiveSearch.Searching;
        var result = await Task.Run(() => _online().TryFetchAsync());
        if (result.Leaderboard is { } leaderboard) _archive.Store(leaderboard);
        ArchiveSearch = result.Status is FetchStatus.Found or FetchStatus.NotFound ? ArchiveSearch.Idle : ArchiveSearch.Unreachable;
    }

    public override Task OnDisappearingAsync()
    {
        _refresher.Hide();
        CloseSheet();
        return Task.CompletedTask;
    }

    public void SelectTab(LeaderboardTab tab)
    {
        if (tab == Tab) return;
        _tab = tab;
        OnPropertyChanged(nameof(Tab));
        CloseSheet();
    }

    /// <summary>Ouvre la fiche sur le volet qui correspond à l'onglet d'où l'on vient.</summary>
    public void OpenSheet(long playerId)
    {
        SheetTab = Tab == LeaderboardTab.ByMode ? PlayerSheetTab.ByMode : PlayerSheetTab.Podium;
        Sheet = BuildSheet(_data, playerId);
    }

    public void CloseSheet() => Sheet = null;

    public void Dispose()
    {
        _refresher.Dispose();
        _archive.Changed -= OnArchiveChanged;
    }

    private async Task LoadAsync()
    {
        var stats = await _repository.GetLeaderboardAsync().ConfigureAwait(false);
        var hits = await _repository.GetNumberHitsAsync().ConfigureAwait(false);
        var data = new Data(stats, FavoriteNumbers.ByPlayer(hits));
        var state = BuildState(stats);

        _data = data;
        if (Sheet is { } open) Sheet = BuildSheet(data, open.PlayerId);
        State = state;
    }

    /// <summary>
    /// Seuls les joueurs ayant réellement joué sont classés : une fiche créée et jamais utilisée
    /// monterait sinon sur le podium. L'ordre est celui de la requête (victoires, points de podium,
    /// parties jouées, nom).
    /// </summary>
    private static LeaderboardState BuildState(IReadOnlyList<PlayerStatAggregate> stats)
    {
        var ranked = stats.Where(stat => stat.GamesPlayed > 0).Select((stat, index) => BuildRow(stat, index + 1)).ToList();
        var neverPlayed = stats.Where(stat => stat.GamesPlayed == 0).Select(stat => stat.Name).ToList();
        return new LeaderboardState
        {
            IsLoaded = true,
            Ranked = ranked,
            Podium = ranked.Take(3).ToList(),
            Others = ranked.Skip(3).ToList(),
            NeverPlayed = neverPlayed.Count == 0 ? null : $"Jamais joué : {string.Join(", ", neverPlayed)}",
        };
    }

    private static LeaderboardRow BuildRow(PlayerStatAggregate stat, int position)
    {
        var games = FrenchText.Count(stat.GamesPlayed, "partie", "parties");
        return new LeaderboardRow
        {
            Position = position,
            PlayerId = stat.PlayerId,
            Name = stat.Name,
            ColorHex = stat.AvatarColorHex,
            Wins = FrenchText.Count(stat.FirstPlaces, "victoire", "victoires"),
            Games = games,
            Summary = $"{stat.FirstPlaces} V · {games}",
            Points = FrenchText.Count(stat.PodiumPoints, "pt", "pts"),
            ModeValues =
            [
                $"{stat.GamesPlayed}", $"{stat.X01Wins}", $"{stat.CricketWins}", $"{stat.KillerWins}", $"{stat.DuoWins}",
                PlayerSheet.Percent(stat.WinRatio, 0),
            ],
        };
    }

    private static PlayerSheet? BuildSheet(Data data, long playerId)
    {
        foreach (var stat in data.Stats)
        {
            if (stat.PlayerId == playerId) return PlayerSheet.Build(stat, data.Numbers.GetValueOrDefault(playerId) ?? []);
        }

        return null;
    }

    private void OnArchiveChanged()
    {
        BuildArchive();
        OnPropertyChanged(nameof(HasArchive));
    }

    private void BuildArchive()
    {
        _archivedRows = _archive.Players
            .OrderByDescending(player => player.Wins)
            .ThenByDescending(player => player.PodiumPoints)
            .ThenByDescending(player => player.Games)
            .ThenBy(player => player.Name, StringComparer.OrdinalIgnoreCase)
            .Select((player, index) => new ArchivedRow(index + 1, player.Name, player.ColorHex,
            [
                $"{player.Games}", $"{player.Wins}", $"{player.Seconds}", $"{player.Thirds}", $"{player.PodiumPoints}",
                player.X01Ppr is { } ppr ? FrenchNumber.Format(ppr, 1) : "–",
            ]))
            .ToList();
        _archivedDate = _archive.UpdatedAt is { } date
            ? $"{FrenchDateFormat.DayMonth(date.ToUnixTimeMilliseconds())} {date.ToLocalTime().Year}"
            : null;
    }

    private sealed record Data(
        IReadOnlyList<PlayerStatAggregate> Stats, IReadOnlyDictionary<long, IReadOnlyList<PlayerNumberHits>> Numbers);
}
