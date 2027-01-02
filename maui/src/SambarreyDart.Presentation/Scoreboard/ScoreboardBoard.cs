using System.Globalization;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// L'écran de partie prêt à afficher, calculé une fois par état. Seul ce que le jeu en cours utilise est rempli.
/// </summary>
public sealed class ScoreboardBoard
{
    private const int KillerTargets = 20;

    public static ScoreboardBoard Empty { get; } = new();

    public string Title { get; private init; } = "";

    /// <summary>Règle et numéro du tour, dans la barre du haut.</summary>
    public string Subtitle { get; private init; } = "";

    public int DartsRemaining { get; private init; } = 3;
    public KillerDrawView? Draw { get; private init; }
    public X01ActiveView? Active { get; private init; }
    public IReadOnlyList<X01RowView> Rows { get; private init; } = [];
    public IReadOnlyList<CricketColumnView> Columns { get; private init; } = [];
    public IReadOnlyList<KillerCardView> KillerCards { get; private init; } = [];
    public IReadOnlyList<KillerTeamView> KillerTeams { get; private init; } = [];
    public TurnBarView? TurnBar { get; private init; }

    /// <summary>Rempli seulement en pavé seul.</summary>
    public StripView? Strip { get; private init; }

    public VictoryView? Victory { get; private init; }

    /// <param name="keypadOnly">Le tableau est sur la télé : seul le bandeau du lanceur est préparé.</param>
    /// <param name="onTv">Une télé affiche la partie.</param>
    public static ScoreboardBoard From(ScoreboardUiState state, bool keypadOnly, bool onTv)
    {
        if (!state.IsLoaded) return Empty;

        var draw = BuildDraw(state);
        var turn = BuildTurn(state);
        var darts = BuildDarts(state);
        var checkout = BuildCheckout(state);
        var isX01 = state.GameType.IsX01();
        var showsBoard = !keypadOnly && draw is null;

        return new ScoreboardBoard
        {
            Title = state.MatchTitle,
            Subtitle = BuildSubtitle(state, keypadOnly && onTv),
            DartsRemaining = Math.Clamp(3 - state.CurrentTurnDarts.Count, 1, 3),
            Draw = draw,
            Active = showsBoard && isX01
                ? new X01ActiveView(
                    turn, state.ActivePlayerRemainingScore ?? 0,
                    state.ActiveTeamNumber is null ? AverageOf(state, state.ActivePlayerId) : null,
                    darts, checkout, BuildBust(state))
                : null,
            Rows = showsBoard && isX01 ? BuildRows(state) : [],
            Columns = showsBoard && state.GameType.IsCricket() ? BuildColumns(state) : [],
            KillerCards = showsBoard && state.GameType.IsKiller() && state.TeamNumbers.Count == 0 ? BuildKillerCards(state) : [],
            KillerTeams = showsBoard && state.GameType.IsKiller() && state.TeamNumbers.Count > 0 ? BuildKillerTeams(state) : [],
            TurnBar = showsBoard && !isX01 ? new TurnBarView(turn, darts) : null,
            Strip = keypadOnly && draw is null
                ? new StripView(turn, BuildHeadline(state), darts, checkout, BuildBust(state))
                : null,
            Victory = BuildVictory(state),
        };
    }

    private static string BuildSubtitle(ScoreboardUiState state, bool scoresOnTv)
    {
        if (state.IsKillerDrawPhase) return "Tirage des chiffres";
        var rule = scoresOnTv ? "Les scores sont sur la télé"
            : state.GameType.IsX01() ? (state.DoubleOut ? "Sortie en double" : "Finition simple")
            : state.GameType == GameType.Killer ? "Classique"
            : null;
        return rule is null ? $"Tour {state.TurnIndex}" : $"{rule} · Tour {state.TurnIndex}";
    }

    private static TurnView BuildTurn(ScoreboardUiState state) => new(
        state.ActiveTurnPrefix.TrimEnd(), state.ActiveTurnName, state.ActiveTurnInitial, state.ActiveTurnColorHex,
        state.ActiveTeamNumber is { } team ? MembersOf(state, team) : null);

    /// <summary>La main est déjà passée au suivant : le message dit qui a raté, sinon il semble viser celui qui lance.</summary>
    private static string? BuildBust(ScoreboardUiState state)
    {
        var players = state.X01Players;
        if (state.BustMessage is not { } message || players.Count < 2) return state.BustMessage;
        var active = 0;
        while (active < players.Count - 1 && players[active].PlayerId != state.ActivePlayerId) active++;
        return $"{players[(active + players.Count - 1) % players.Count].Name} · {message}";
    }

    private static DartsView BuildDarts(ScoreboardUiState state)
    {
        var darts = state.CurrentTurnDarts;
        string? At(int index) => index < darts.Count ? darts[index].Text : null;
        return new DartsView(
            At(0), At(1), At(2), state.GameType.IsX01() && darts.Count > 0 ? darts.Sum(dart => dart.Points) : null);
    }

    private static CheckoutView? BuildCheckout(ScoreboardUiState state) =>
        state.Winner is null && state.ActivePlayerRemainingScore is { } remaining and <= CheckoutHelper.MaxCheckout
            ? new CheckoutView(new(state.CheckoutOptions.Select(option => option.Replace(" ", " · "))))
            : null;

    /// <summary>Les autres, en commençant par le prochain à lancer : c'est lui qui se prépare.</summary>
    private static List<X01RowView> BuildRows(ScoreboardUiState state)
    {
        var rows = new List<X01RowView>();
        if (state.TeamNumbers.Count > 0)
        {
            var teams = state.TeamNumbers;
            var active = IndexOf(teams, state.ActiveTeamNumber ?? teams[0]);
            for (var i = 1; i < teams.Count; i++)
            {
                var team = teams[(active + i) % teams.Count];
                var member = state.X01Players.First(player => TeamOf(state, player.PlayerId) == team);
                rows.Add(new X01RowView(
                    team, TeamPalette.LabelOf(team), $"{team}", TeamPalette.ColorOf(team), MembersOf(state, team),
                    member.RemainingScore, null, null));
            }

            return rows;
        }

        var players = state.X01Players;
        var current = 0;
        while (current < players.Count - 1 && players[current].PlayerId != state.ActivePlayerId) current++;
        for (var i = 1; i < players.Count; i++)
        {
            var player = players[(current + i) % players.Count];
            rows.Add(new X01RowView(
                player.PlayerId, player.Name, player.Name, player.AvatarColorHex, null, player.RemainingScore,
                state.LastTurnByPlayerId.TryGetValue(player.PlayerId, out var last) ? last : null,
                AverageOf(state, player.PlayerId)));
        }

        return rows;
    }

    /// <summary>En duo, marques et points sont communs : une colonne par équipe.</summary>
    private static List<CricketColumnView> BuildColumns(ScoreboardUiState state)
    {
        CricketColumnView Column(long key, string title, string badge, string color, CricketPlayerState player, bool isActive) =>
            new(key, title, badge, color, player.Score, new(CricketEngine.TargetNumbers.Select(player.MarksOf)), isActive);

        if (state.TeamNumbers.Count == 0)
        {
            return state.CricketPlayers.Select(player => Column(
                player.PlayerId, player.Name, player.Name, player.AvatarColorHex, player, player.PlayerId == state.ActivePlayerId)).ToList();
        }

        return state.TeamNumbers.Order().Select(team => Column(
            team, MembersOf(state, team), $"{team}", TeamPalette.ColorOf(team),
            state.CricketPlayers.First(player => TeamOf(state, player.PlayerId) == team), team == state.ActiveTeamNumber)).ToList();
    }

    private static List<KillerCardView> BuildKillerCards(ScoreboardUiState state)
    {
        var competitive = state.GameType.IsCompetitiveKiller();
        return state.KillerPlayers.Select(player => new KillerCardView(
            player.PlayerId, player.Name, player.AvatarColorHex, player.TargetNumber, player.Touches,
            player.IsEliminated ? KillerStatus.Eliminated
            : competitive ? KillerStatus.Lives
            : player.IsKiller ? KillerStatus.Killer
            : KillerStatus.Climbing,
            player.PlayerId == state.ActivePlayerId)).ToList();
    }

    private static List<KillerTeamView> BuildKillerTeams(ScoreboardUiState state) =>
        state.TeamNumbers.Select(team =>
        {
            var members = state.KillerPlayers.Where(player => TeamOf(state, player.PlayerId) == team).ToList();
            return new KillerTeamView(
                team, TeamPalette.LabelOf(team), TeamPalette.ColorOf(team), members.Sum(player => player.Touches),
                members.All(player => player.IsEliminated), team == state.ActiveTeamNumber,
                new(members.Select(player => new KillerTargetView(
                    player.PlayerId, player.Name, player.AvatarColorHex, player.TargetNumber, player.Touches, player.IsEliminated))));
        }).ToList();

    private static string BuildHeadline(ScoreboardUiState state)
    {
        if (state.ActivePlayerRemainingScore is { } remaining) return $"{remaining}";
        if (state.GameType.IsCricket())
        {
            return $"{state.CricketPlayers.FirstOrDefault(player => player.PlayerId == state.ActivePlayerId)?.Score ?? 0} pts";
        }

        // En duo, l'équipe défend tous ses chiffres encore debout, quel que soit celui qui lance.
        var targets = state.ActiveTeamNumber is { } team
            ? state.KillerPlayers.Where(player => !player.IsEliminated && TeamOf(state, player.PlayerId) == team)
            : state.KillerPlayers.Where(player => player.PlayerId == state.ActivePlayerId);
        return "N° " + string.Join(" · ", targets.Select(player => player.TargetNumber));
    }

    private static KillerDrawView? BuildDraw(ScoreboardUiState state)
    {
        if (!state.IsKillerDrawPhase) return null;
        var drawing = state.KillerPlayers.First(player => player.TargetNumber == 0);
        var cells = Enumerable.Range(1, KillerTargets).Select(number =>
        {
            var owner = state.KillerPlayers.FirstOrDefault(player => player.TargetNumber == number);
            return new DrawCellView(number, owner?.Name, owner?.AvatarColorHex);
        });
        return new KillerDrawView(drawing.PlayerId, drawing.Name, drawing.AvatarColorHex, new(cells));
    }

    private static VictoryView? BuildVictory(ScoreboardUiState state)
    {
        if (state.Winner is not { } winner) return null;
        var members = state.WinningTeamMemberNames();
        var team = members.Count > 0 ? state.WinningTeamNumber : null;

        // En duo, le roi n'a pas besoin d'avoir lancé la fléchette gagnante : il suffit qu'il soit dans l'équipe.
        var isKing = team is null ? King.IsKing(winner.Name) : members.Any(King.IsKing);
        return new VictoryView(
            isKing ? "GLOIRE AU ROI !" : "VICTOIRE !",
            team is { } number ? $"ÉQUIPE {number}" : winner.Name,
            team is { } badge ? $"{badge}" : winner.Name,
            team is { } color ? TeamPalette.ColorOf(color) : winner.AvatarColorHex,
            team is null ? null : string.Join(" + ", members),
            isKing ? "Je savais que vous alliez gagner." : team is null ? "A remporté la partie !" : "Remporte la partie !",
            isKing,
            state.KillerPlayers.Any(player => player.IsEliminated && King.IsKing(player.Name)));
    }

    private static string? AverageOf(ScoreboardUiState state, long playerId) =>
        state.AverageByPlayerId.TryGetValue(playerId, out var average)
            ? average.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',')
            : null;

    private static string MembersOf(ScoreboardUiState state, int team) =>
        string.Join(" + ", state.Roster().Where(player => TeamOf(state, player.Id) == team).Select(player => player.Name));

    private static int? TeamOf(ScoreboardUiState state, long playerId) =>
        state.TeamByPlayerId.TryGetValue(playerId, out var team) ? team : null;

    private static int IndexOf(IReadOnlyList<int> items, int value)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] == value) return i;
        }

        return 0;
    }
}
