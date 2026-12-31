using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>Alerte plein écran du Killer : nouveau tueur ou joueur éliminé.</summary>
public abstract record KillerAlert(string PlayerName)
{
    public sealed record BecameKiller(string PlayerName) : KillerAlert(PlayerName);

    public sealed record Eliminated(string PlayerName) : KillerAlert(PlayerName);
}

/// <summary>
/// Tout ce que l'écran de partie affiche. Jamais modifié en place, seulement remplacé ; ce qui en
/// découle est calculé une fois, à la première lecture.
/// </summary>
public sealed class ScoreboardUiState
{
    private const string DefaultAvatarColor = "#FF6200EE";

    private readonly Lazy<(string Name, string ColorHex)> _activePlayer;
    private readonly Lazy<IReadOnlyList<int>> _teamNumbers;

    public ScoreboardUiState()
    {
        _activePlayer = new(FindActivePlayer);
        _teamNumbers = new(FindTeamNumbers);
    }

    public long MatchId { get; init; }
    public GameType GameType { get; init; } = GameType.X01_501;
    public int StartingScore { get; init; } = 501;
    public bool DoubleOut { get; init; } = true;
    public bool IsCutThroat { get; init; }
    public IReadOnlyList<PlayerGameState> X01Players { get; init; } = [];
    public IReadOnlyList<CricketPlayerState> CricketPlayers { get; init; } = [];
    public IReadOnlyList<KillerPlayerState> KillerPlayers { get; init; } = [];
    public long ActivePlayerId { get; init; }
    public IReadOnlyList<DartThrowDisplay> CurrentTurnDarts { get; init; } = [];

    /// <summary>Plusieurs façons de finir, la meilleure en premier ; vide si aucune.</summary>
    public IReadOnlyList<string> CheckoutOptions { get; init; } = [];

    public string? BustMessage { get; init; }
    public PlayerEntity? Winner { get; init; }
    public int TurnIndex { get; init; } = 1;
    public KillerAlert? KillerAlert { get; init; }

    /// <summary>Joueur → numéro d'équipe, uniquement renseigné dans les modes duo.</summary>
    public IReadOnlyDictionary<long, int> TeamByPlayerId { get; init; } = new Dictionary<long, int>();

    /// <summary>Équipe gagnante en duo : c'est elle qui l'emporte, pas le lanceur seul.</summary>
    public int? WinningTeamNumber { get; init; }

    /// <summary>X01 : dernière volée terminée de chaque joueur (points marqués) ; absent s'il n'a pas encore joué.</summary>
    public IReadOnlyDictionary<long, int> LastTurnByPlayerId { get; init; } = new Dictionary<long, int>();

    /// <summary>X01 : moyenne par volée de trois fléchettes de chaque joueur dans cette partie.</summary>
    public IReadOnlyDictionary<long, double> AverageByPlayerId { get; init; } = new Dictionary<long, double>();

    /// <summary>Faux tant que la partie n'a pas été lue en base.</summary>
    public bool IsLoaded => ActivePlayerId != 0;

    public string MatchTitle => GameType switch
    {
        GameType.CricketTeam => "Cricket duo",
        GameType.Cricket => IsCutThroat ? "Cricket cut-throat" : "Cricket",
        GameType.KillerCompetitiveTeam => "Killer compétitif duo",
        GameType.KillerCompetitive => "Killer compétitif",
        GameType.Killer => "Killer",
        GameType.X01Team => $"{StartingScore} duo",
        _ => $"{StartingScore}",
    };

    /// <summary>Nom du joueur dont c'est le tour, quel que soit le jeu.</summary>
    public string ActivePlayerName => _activePlayer.Value.Name;

    public string ActivePlayerColorHex => _activePlayer.Value.ColorHex;

    /// <summary>
    /// Équipe qui doit lancer ; null en solo. En équipe, l'ordre des joueurs ne compte pas : l'équipe
    /// prend son tour et décide sur le moment lequel de ses membres lance. Rien n'affiche le tirage interne.
    /// </summary>
    public int? ActiveTeamNumber =>
        GameType.IsTeamMode() && TeamByPlayerId.TryGetValue(ActivePlayerId, out var team) ? team : null;

    /// <summary>Ce qu'annoncent le bandeau, la télé et la voix : une équipe, ou un joueur.</summary>
    public string ActiveTurnName => ActiveTeamNumber is { } team ? TeamPalette.LabelOf(team) : ActivePlayerName;

    /// <summary>Pastille du bandeau : le numéro d'équipe en duo, « Équipe 2 » y mettrait un « É » identique pour toutes.</summary>
    public string ActiveTurnInitial => ActiveTeamNumber?.ToString() ?? ActivePlayerName;

    /// <summary>« Au tour de l'Équipe 2 », mais « Au tour de Laura » : deviner l'élision du nom donnerait « l'Élodie ».</summary>
    public string ActiveTurnPrefix => ActiveTeamNumber is null ? "AU TOUR DE " : "AU TOUR DE L'";

    /// <summary>Couleur du même bandeau : celle de l'équipe en duo, du joueur sinon.</summary>
    public string ActiveTurnColorHex =>
        ActiveTeamNumber is { } team ? TeamPalette.ColorOf(team) : ActivePlayerColorHex;

    /// <summary>Score restant du joueur actif, uniquement pertinent en X01.</summary>
    public int? ActivePlayerRemainingScore => X01Players.FirstOrDefault(p => p.PlayerId == ActivePlayerId)?.RemainingScore;

    /// <summary>Le Killer commence par une phase de tirage tant qu'un chiffre manque.</summary>
    public bool IsKillerDrawPhase => GameType.IsKiller() && KillerPlayers.Any(player => player.TargetNumber == 0);

    /// <summary>Numéros d'équipe, dans leur ordre de passage (celui des joueurs enregistrés). Vide en solo.</summary>
    public IReadOnlyList<int> TeamNumbers => _teamNumbers.Value;

    public IReadOnlyList<long> PlayerIdsOfTeam(int teamNumber) =>
        TeamByPlayerId.Where(entry => entry.Value == teamNumber).Select(entry => entry.Key).ToList();

    /// <summary>Noms des membres de l'équipe gagnante, pour l'écran de victoire en duo.</summary>
    public IReadOnlyList<string> WinningTeamMemberNames()
    {
        if (WinningTeamNumber is not { } team) return [];
        return Roster().Where(player => TeamByPlayerId.TryGetValue(player.Id, out var number) && number == team)
            .Select(player => player.Name)
            .ToList();
    }

    /// <summary>Les joueurs de la partie, dans l'ordre de passage, quel que soit le jeu.</summary>
    public IEnumerable<(long Id, string Name, string ColorHex)> Roster() =>
        GameType.IsCricket() ? CricketPlayers.Select(p => (p.PlayerId, p.Name, p.AvatarColorHex))
        : GameType.IsKiller() ? KillerPlayers.Select(p => (p.PlayerId, p.Name, p.AvatarColorHex))
        : X01Players.Select(p => (p.PlayerId, p.Name, p.AvatarColorHex));

    private (string, string) FindActivePlayer()
    {
        foreach (var (id, name, colorHex) in Roster())
        {
            if (id == ActivePlayerId) return (name, colorHex);
        }

        return ("", DefaultAvatarColor);
    }

    private IReadOnlyList<int> FindTeamNumbers() =>
        GameType.IsTeamMode()
            ? Roster().Where(player => TeamByPlayerId.ContainsKey(player.Id))
                .Select(player => TeamByPlayerId[player.Id]).Distinct().ToList()
            : [];
}
