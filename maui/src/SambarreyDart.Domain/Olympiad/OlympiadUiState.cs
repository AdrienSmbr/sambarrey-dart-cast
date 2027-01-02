using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>Une équipe telle que l'écran l'affiche : sa fiche, ses joueurs, son bilan.</summary>
public sealed record OlympiadTeamRow(
    OlympiadTeamEntity Team,
    IReadOnlyList<PlayerEntity> Members,
    OlympiadStanding Standing);

/// <summary>Une partie de fléchettes proposée au choix, avec de quoi la reconnaître.</summary>
public sealed record DartsMatchOption(
    MatchEntity Match,
    IReadOnlyList<string> PlayerNames,
    string? WinnerName,
    bool IsSelected);

/// <summary>Une rencontre de l'olympiade, prête à afficher.</summary>
/// <param name="Sets">Manches jouées, dans l'ordre. Vide tant que la rencontre n'a pas été disputée.</param>
public sealed record OlympiadMatchRow(
    long Id,
    OlympiadSport Sport,
    long TeamAId,
    long TeamBId,
    string TeamAName,
    string TeamBName,
    string TeamAColorHex,
    string TeamBColorHex,
    IReadOnlyList<SetScore> Sets,
    IReadOnlyList<PlayerEntity> TeamAPlayers,
    IReadOnlyList<PlayerEntity> TeamBPlayers,
    long PlayedAt)
{
    public int SetsWonA => Sets.Count(set => set.A > set.B);

    public int SetsWonB => Sets.Count(set => set.B > set.A);

    public bool IsPlayed => Sets.Count > 0;

    public bool IsDraw => IsPlayed && SetsWonA == SetsWonB;

    /// <summary>La même rencontre, réduite à ce qui compte pour le classement.</summary>
    public OlympiadMatchResult ToResult() => new(Sport, TeamAId, TeamBId, Sets);
}

/// <summary>
/// Tout ce que l'écran d'une olympiade (et sa diffusion sur la télé) affiche.
/// Construit par <see cref="OlympiadStateBuilder"/>, jamais stocké : tout se recalcule.
/// </summary>
public sealed record OlympiadUiState
{
    public OlympiadEntity? Olympiad { get; init; }

    /// <summary>Équipes rangées par classement général.</summary>
    public IReadOnlyList<OlympiadTeamRow> Teams { get; init; } = [];

    /// <summary>Scores bruts par épreuve et par équipe, rencontres et fléchettes comprises.</summary>
    public IReadOnlyDictionary<OlympiadSport, IReadOnlyDictionary<long, double>> Scores { get; init; } =
        new Dictionary<OlympiadSport, IReadOnlyDictionary<long, double>>();

    public IReadOnlyList<OlympiadMatchRow> Matches { get; init; } = [];

    public IReadOnlyList<DartsMatchOption> DartsMatches { get; init; } = [];

    public IReadOnlyList<PlayerEntity> AllPlayers { get; init; } = [];

    /// <summary>Nombre d'équipes notées dans une épreuve, pour la pastille de résumé.</summary>
    public int ScoredTeamCount(OlympiadSport sport) =>
        Scores.TryGetValue(sport, out var byTeam) ? byTeam.Count : 0;

    public IReadOnlyList<OlympiadMatchRow> MatchesOf(OlympiadSport sport) =>
        Matches.Where(match => match.Sport == sport).ToList();

    public int SelectedDartsMatchCount => DartsMatches.Count(option => option.IsSelected);
}
