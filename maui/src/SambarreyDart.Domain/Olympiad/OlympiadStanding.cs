using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>Le bilan d'une équipe sur toute l'olympiade.</summary>
/// <param name="TeamId">L'équipe.</param>
/// <param name="Rank">Sa place au général (classement sportif : 1, 1, 3).</param>
/// <param name="TotalPoints">Somme de ses points d'olympiade.</param>
/// <param name="PointsBySport">Points d'olympiade épreuve par épreuve. Absent = épreuve non disputée.</param>
/// <param name="ValueBySport">Scores bruts, tels que saisis : ce sont eux qu'on montre à côté des points.</param>
public sealed record OlympiadStanding(
    long TeamId,
    int Rank,
    int TotalPoints,
    IReadOnlyDictionary<OlympiadSport, int> PointsBySport,
    IReadOnlyDictionary<OlympiadSport, double> ValueBySport);
