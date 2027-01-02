using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Setup;

/// <summary>Les trois jeux de base. Duo et compétitif sont des variantes, pas des jeux à part.</summary>
public enum GameFamily { X01, Cricket, Killer }

/// <summary>Une équipe et ses membres, dans l'ordre où ils lancent au sein de l'équipe.</summary>
public sealed record TeamLineup(int TeamNumber, IReadOnlyList<PlayerEntity> Members);

/// <summary>
/// Tout ce qu'on règle avant de lancer une partie, indépendamment de l'écran qui l'affiche : la tablette
/// et le téléphone le présentent différemment, mais partagent ces règles.
/// </summary>
public sealed class GameSetupState(Random? random = null)
{
    /// <summary>
    /// Quinze équipes au plus : à deux par équipe, la soirée peut dépasser les huit joueurs, et
    /// <see cref="TeamPalette"/> donne une couleur distincte à chacune.
    /// </summary>
    public const int MaxTeams = 15;

    public static IReadOnlyList<int> StartingScores { get; } = [301, 501, 701];

    private readonly Random _random = random ?? Random.Shared;
    private readonly List<long> _selectedIds = [];
    private readonly Dictionary<long, int> _teamByPlayerId = [];

    /// <summary>
    /// Ordre de passage des équipes, celles au-delà du nombre demandé comprises : elles reprennent leur
    /// place si on remonte le compteur.
    /// </summary>
    private readonly List<int> _teamOrder = Enumerable.Range(1, MaxTeams).ToList();

    public GameFamily Family { get; private set; } = GameFamily.X01;

    /// <summary>Partie en équipes. Au Killer, suppose <see cref="IsCompetitive"/>.</summary>
    public bool IsDuo { get; private set; }

    /// <summary>Killer seulement : cinq vies chacun.</summary>
    public bool IsCompetitive { get; private set; }

    public int StartingScore { get; set; } = 301;

    /// <summary>Finition en double, décochée par défaut : la règle officielle, mais pas celle de la maison.</summary>
    public bool DoubleOut { get; set; }

    public int TeamCount { get; private set; } = 2;

    /// <summary>Joueurs retenus, dans l'ordre de passage (hors duo).</summary>
    public IReadOnlyList<long> SelectedIds => _selectedIds;

    public IReadOnlyDictionary<long, int> TeamByPlayerId => _teamByPlayerId;

    /// <summary>
    /// Type réellement enregistré. Le score choisi distingue un 301 d'un 501 pour que les statistiques ne
    /// les mélangent pas ; un 701 compte avec les 501.
    /// </summary>
    public GameType GameType => Family switch
    {
        GameFamily.Killer when IsCompetitive && IsDuo => GameType.KillerCompetitiveTeam,
        GameFamily.Killer when IsCompetitive => GameType.KillerCompetitive,
        GameFamily.Killer => GameType.Killer,
        GameFamily.Cricket => IsDuo ? GameType.CricketTeam : GameType.Cricket,
        _ when IsDuo => GameType.X01Team,
        _ => StartingScore == 301 ? GameType.X01_301 : GameType.X01_501,
    };

    public string Label => LabelOf(GameType, StartingScore);

    /// <summary>Nom de la partie, avec son vrai score de départ.</summary>
    public static string LabelOf(GameType type, int startingScore) => type switch
    {
        GameType.X01Team => $"{startingScore} duo",
        _ when type.IsX01() => $"{startingScore}",
        _ => type.Label(),
    };

    // --------------------------------------------------------------- JEU

    public void SelectFamily(GameFamily family)
    {
        Family = family;
        // Le Killer classique n'a pas de vies à mettre en commun : seul le compétitif se joue en équipes.
        if (family == GameFamily.Killer && IsDuo) IsCompetitive = true;
    }

    public void SetDuo(bool isDuo)
    {
        IsDuo = isDuo;
        if (isDuo && Family == GameFamily.Killer) IsCompetitive = true;
    }

    public void SetCompetitive(bool isCompetitive)
    {
        IsCompetitive = isCompetitive;
        if (!isCompetitive) IsDuo = false;
    }

    // ----------------------------------------------------------- JOUEURS

    /// <summary>Place du joueur dans la sélection, à partir de 1 ; 0 s'il n'est pas retenu.</summary>
    public int PositionOf(long playerId) => _selectedIds.IndexOf(playerId) + 1;

    public void Toggle(long playerId)
    {
        if (_selectedIds.Remove(playerId))
        {
            _teamByPlayerId.Remove(playerId);
            return;
        }

        _selectedIds.Add(playerId);
        // Alternance dans l'ordre de sélection : les équipes sont équilibrées d'entrée.
        _teamByPlayerId[playerId] = (_selectedIds.Count - 1) % TeamCount + 1;
    }

    /// <summary>Oublie les joueurs supprimés entre-temps.</summary>
    public void KeepOnly(IReadOnlyDictionary<long, PlayerEntity> players)
    {
        for (var i = _selectedIds.Count - 1; i >= 0; i--)
        {
            var id = _selectedIds[i];
            if (players.ContainsKey(id)) continue;
            _selectedIds.RemoveAt(i);
            _teamByPlayerId.Remove(id);
        }
    }

    public void MovePlayer(int from, int to) => Move(_selectedIds, from, to);

    public void ShufflePlayers()
    {
        var ids = _selectedIds.ToArray();
        _random.Shuffle(ids);
        _selectedIds.Clear();
        _selectedIds.AddRange(ids);
    }

    public IReadOnlyList<PlayerEntity> OrderedPlayers(IReadOnlyDictionary<long, PlayerEntity> players)
    {
        var ordered = new List<PlayerEntity>(_selectedIds.Count);
        foreach (var id in _selectedIds)
        {
            if (players.TryGetValue(id, out var player)) ordered.Add(player);
        }
        return ordered;
    }

    // ----------------------------------------------------------- ÉQUIPES

    /// <summary>Change le nombre d'équipes et ramène dans les limites les joueurs d'une équipe disparue.</summary>
    public void ChangeTeamCount(int count)
    {
        TeamCount = Math.Clamp(count, 2, MaxTeams);
        foreach (var id in _selectedIds)
        {
            var team = _teamByPlayerId[id];
            if (team > TeamCount) _teamByPlayerId[id] = (team - 1) % TeamCount + 1;
        }
    }

    /// <summary>Envoie le joueur dans l'équipe suivante.</summary>
    public void CycleTeam(long playerId)
    {
        if (!_teamByPlayerId.TryGetValue(playerId, out var team)) return;
        _teamByPlayerId[playerId] = team >= TeamCount ? 1 : team + 1;
    }

    /// <summary>Rattache le joueur à l'équipe voulue, sans passer par les précédentes.</summary>
    public void AssignTeam(long playerId, int team)
    {
        if (team < 1 || team > TeamCount || !_teamByPlayerId.ContainsKey(playerId)) return;
        _teamByPlayerId[playerId] = team;
    }

    /// <summary>Tirage au sort : les équipes sont équilibrées à un joueur près.</summary>
    public void AssignRandomTeams()
    {
        var ids = _selectedIds.ToArray();
        _random.Shuffle(ids);
        for (var i = 0; i < ids.Length; i++) _teamByPlayerId[ids[i]] = i % TeamCount + 1;
    }

    /// <summary>Les équipes dans leur ordre de passage, y compris celles restées vides.</summary>
    public IReadOnlyList<TeamLineup> Lineups(IReadOnlyDictionary<long, PlayerEntity> players)
    {
        var ordered = OrderedPlayers(players);
        var lineups = new List<TeamLineup>(TeamCount);
        foreach (var team in _teamOrder)
        {
            if (team > TeamCount) continue;
            lineups.Add(new TeamLineup(team, ordered.Where(player => _teamByPlayerId[player.Id] == team).ToList()));
        }
        return lineups;
    }

    /// <summary>Déplace une équipe dans l'ordre de passage ; les positions sont celles de <see cref="Lineups"/>.</summary>
    public void MoveTeam(int from, int to)
    {
        var current = _teamOrder.Where(team => team <= TeamCount).ToList();
        if (to < 0 || to >= current.Count) return;
        Move(current, from, to);
        current.AddRange(_teamOrder.Where(team => team > TeamCount));
        _teamOrder.Clear();
        _teamOrder.AddRange(current);
    }

    /// <summary>
    /// Les identifiants à enregistrer, dans l'ordre où ils lanceront. En duo, la partie passe d'une équipe
    /// à l'autre à chaque volée : les équipes sont entrelacées.
    /// </summary>
    public IReadOnlyList<long> PlayOrder(IReadOnlyDictionary<long, PlayerEntity> players)
    {
        var order = GameType.IsTeamMode()
            ? TeamOrder.InterleaveTeams(Lineups(players).Select(lineup => lineup.Members).ToList())
            : OrderedPlayers(players);
        return order.Select(player => player.Id).ToList();
    }

    private static void Move<T>(List<T> items, int from, int to)
    {
        if (from < 0 || from >= items.Count) return;
        var target = Math.Clamp(to, 0, items.Count - 1);
        if (target == from) return;
        var item = items[from];
        items.RemoveAt(from);
        items.Insert(target, item);
    }
}
