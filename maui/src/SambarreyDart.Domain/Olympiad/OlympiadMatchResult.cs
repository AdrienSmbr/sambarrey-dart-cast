using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// Une rencontre entre deux équipes, réduite à ce qui compte pour le classement.
///
/// Les manches sont rangées dans l'ordre ; celles qui n'ont pas été jouées ne
/// sont tout simplement pas là.
/// </summary>
public sealed record OlympiadMatchResult(
    OlympiadSport Sport,
    long TeamAId,
    long TeamBId,
    IReadOnlyList<SetScore> Sets)
{
    public int SetsWonA => Sets.Count(set => set.A > set.B);

    public int SetsWonB => Sets.Count(set => set.B > set.A);

    /// <summary>L'équipe gagnante, ou null si les deux ont pris le même nombre de manches.</summary>
    public long? WinnerTeamId
    {
        get
        {
            var wonA = SetsWonA;
            var wonB = SetsWonB;
            return wonA > wonB ? TeamAId
                : wonB > wonA ? TeamBId
                : null;
        }
    }

    /// <summary>Faux tant qu'aucune manche n'a été jouée : la rencontre est programmée, pas jouée.</summary>
    public bool IsPlayed => Sets.Count > 0;

    public bool IsDraw => IsPlayed && WinnerTeamId == null;
}
