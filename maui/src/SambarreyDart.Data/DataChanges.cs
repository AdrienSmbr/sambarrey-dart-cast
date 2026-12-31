namespace SambarreyDart.Data;

/// <summary>Les noms des tables, tels que stockés (ceux de l'ancienne app).</summary>
public static class DartTables
{
    public const string Players = "players";
    public const string Matches = "matches";
    public const string MatchPlayers = "match_players";
    public const string Throws = "throws";
    public const string Olympiads = "olympiads";
    public const string OlympiadTeams = "olympiad_teams";
    public const string OlympiadTeamMembers = "olympiad_team_members";
    public const string OlympiadScores = "olympiad_scores";
    public const string OlympiadDartsMatches = "olympiad_darts_matches";
    public const string OlympiadMatches = "olympiad_matches";
    public const string OlympiadMatchSets = "olympiad_match_sets";
    public const string OlympiadMatchPlayers = "olympiad_match_players";
    public const string TrainingSessions = "training_sessions";

    /// <summary>
    /// Toutes les tables, parents avant enfants (clés étrangères).
    ///
    /// C'est aussi la liste de ce que l'export sauvegarde et de ce que l'import accepte : toute table
    /// oubliée ici est une table que la sauvegarde laisse derrière elle sans le dire. Ajouter une
    /// table à la base, c'est l'ajouter ici, à sa place dans l'ordre des dépendances.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Players,
        Matches,
        MatchPlayers,
        Throws,
        Olympiads,
        OlympiadTeams,
        OlympiadTeamMembers,
        OlympiadScores,
        OlympiadDartsMatches,
        OlympiadMatches,
        OlympiadMatchSets,
        OlympiadMatchPlayers,
        TrainingSessions,
    ];

    /// <summary>Tout ce qu'une suppression de joueur peut emporter en cascade, joueur compris.</summary>
    internal static readonly string[] PlayerCascade =
        [Players, MatchPlayers, Throws, OlympiadTeamMembers, OlympiadMatchPlayers, TrainingSessions];

    /// <summary>Tout ce qu'une suppression de partie peut emporter en cascade, partie comprise.</summary>
    internal static readonly string[] MatchCascade = [Matches, MatchPlayers, Throws, OlympiadDartsMatches];

    /// <summary>Une olympiade et tout ce qui en dépend.</summary>
    internal static readonly string[] OlympiadCascade =
    [
        Olympiads, OlympiadTeams, OlympiadTeamMembers, OlympiadScores, OlympiadDartsMatches,
        OlympiadMatches, OlympiadMatchSets, OlympiadMatchPlayers,
    ];

    /// <summary>Une équipe d'olympiade et tout ce qui en dépend.</summary>
    internal static readonly string[] OlympiadTeamCascade =
    [
        OlympiadTeams, OlympiadTeamMembers, OlympiadScores, OlympiadMatches, OlympiadMatchSets, OlympiadMatchPlayers,
    ];

    /// <summary>Une rencontre d'olympiade, ses manches et ses joueurs.</summary>
    internal static readonly string[] OlympiadMatchCascade = [OlympiadMatches, OlympiadMatchSets, OlympiadMatchPlayers];
}

/// <summary>Les tables touchées par une écriture qui vient d'être validée.</summary>
public sealed class DataChangedEventArgs : EventArgs
{
    private readonly HashSet<string> _tables;

    public DataChangedEventArgs(IEnumerable<string> tables)
    {
        _tables = new HashSet<string>(tables, StringComparer.Ordinal);
    }

    /// <summary>Noms des tables touchées (constantes de <see cref="DartTables"/>), cascades comprises.</summary>
    public IReadOnlyCollection<string> Tables => _tables;

    /// <summary>Vrai si l'une au moins des tables données a été touchée.</summary>
    public bool Touches(params string[] tables)
    {
        foreach (var table in tables)
        {
            if (_tables.Contains(table)) return true;
        }
        return false;
    }
}

/// <summary>
/// Ce qui remplace les <c>Flow</c> de Room : les lectures sont de simples instantanés, et cet événement
/// dit quand les relire.
/// </summary>
public interface IDataChangeNotifier
{
    /// <summary>
    /// Levé après chaque écriture validée, avec les tables touchées.
    ///
    /// Levé sur le contexte de l'appelant de l'écriture quand il en a un (le thread UI pour un
    /// ViewModel), sinon sur un thread de travail : un abonné qui touche à l'interface sans connaître
    /// l'appelant doit repasser lui-même sur le thread UI.
    /// </summary>
    event EventHandler<DataChangedEventArgs>? Changed;
}
