using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Presentation.History;

public enum HistoryFilter
{
    All,
    InProgress,
    Completed,
}

/// <summary>Une partie de la liste, textes prêts à afficher.</summary>
public sealed record HistoryRow
{
    public required MatchEntity Match { get; init; }
    public required IReadOnlyList<MatchPlayerEntity> Players { get; init; }
    public required string Game { get; init; }
    public required string Date { get; init; }
    public required bool IsCompleted { get; init; }

    /// <summary>Tous les noms, dans l'ordre de passage.</summary>
    public required string PlayerNames { get; init; }

    /// <summary>Le vainqueur, ou toute l'équipe gagnante ; null si la partie n'est pas finie.</summary>
    public required string? WinnerNames { get; init; }

    public long Id => Match.Id;
}

/// <summary>Bilan direct entre deux joueurs, sur toutes les parties qu'ils ont disputées ensemble.</summary>
public sealed record HeadToHead(int TotalMatches, HeadToHeadSide First, HeadToHeadSide Second)
{
    /// <summary>
    /// Les variantes comptent avec leur mode de base : un Cricket duo reste un Cricket, un Killer
    /// compétitif un Killer. Une victoire revient au vainqueur enregistré de la partie.
    /// </summary>
    public static HeadToHead Compute(PlayerEntity first, PlayerEntity second, IReadOnlyList<HistoryRow> matches) =>
        new(matches.Count, Side(first, matches), Side(second, matches));

    private static HeadToHeadSide Side(PlayerEntity player, IReadOnlyList<HistoryRow> matches)
    {
        int x01 = 0, cricket = 0, killer = 0;
        foreach (var row in matches)
        {
            if (row.Match.WinnerPlayerId != player.Id) continue;
            if (row.Match.GameType.IsCricket()) cricket++;
            else if (row.Match.GameType.IsKiller()) killer++;
            else x01++;
        }

        return new HeadToHeadSide(player.Name, player.AvatarColorHex, x01 + cricket + killer, x01, cricket, killer);
    }
}

public sealed record HeadToHeadSide(string Name, string ColorHex, int Wins, int X01Wins, int CricketWins, int KillerWins);

/// <summary>Ce que montre l'écran, remplacé d'un bloc : jamais à moitié mis à jour.</summary>
public sealed record HistoryState
{
    public static HistoryState Empty { get; } = new();

    /// <summary>Faux tant que la base n'a pas été lue une première fois.</summary>
    public bool IsLoaded { get; init; }

    public IReadOnlyList<PlayerEntity> Players { get; init; } = [];
    public HistoryFilter Filter { get; init; }
    public PlayerEntity? First { get; init; }
    public PlayerEntity? Second { get; init; }
    public HeadToHead? HeadToHead { get; init; }

    /// <summary>Nombre de parties qui passent les filtres.</summary>
    public int Total { get; init; }

    /// <summary>Le début de la liste, seule partie dessinée.</summary>
    public IReadOnlyList<HistoryRow> Rows { get; init; } = [];

    public int Remaining => Total - Rows.Count;
}
