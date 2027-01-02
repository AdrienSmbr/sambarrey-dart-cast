using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Olympiad;

namespace SambarreyDart.Domain.Tests.Olympiad;

/// <summary>Les parties de fléchettes proposées au choix dans une olympiade.</summary>
public class DartsMatchOptionsTests
{
    private static MatchEntity Match(long id, long createdAt, MatchStatus status = MatchStatus.Completed, long? winner = null) =>
        new() { Id = id, GameType = GameType.X01_501, Status = status, CreatedAt = createdAt, WinnerPlayerId = winner };

    private static PlayerEntity Player(long id, string name) => new() { Id = id, Name = name, CreatedAt = 0L };

    private static MatchPlayerEntity Seat(long matchId, long playerId, int order) =>
        new() { MatchId = matchId, PlayerId = playerId, OrderPosition = order };

    private static readonly IReadOnlySet<long> None = new HashSet<long>();

    [Fact]
    public void Seules_les_parties_terminées_sont_proposées()
    {
        var visible = DartsMatchOptions.VisibleMatches(
            [
                Match(3L, 300L, MatchStatus.InProgress),
                Match(2L, 200L, MatchStatus.Abandoned),
                Match(1L, 100L),
            ],
            None);

        Assert.Equal([1L], visible.Select(match => match.Id));
    }

    [Fact]
    public void Seules_les_quarante_plus_récentes_sont_proposées()
    {
        // La base rend les parties de la plus récente à la plus ancienne.
        var matches = Enumerable.Range(0, 60).Select(index => Match(id: 60 - index, createdAt: 1_000L - index)).ToList();

        var visible = DartsMatchOptions.VisibleMatches(matches, None);

        Assert.Equal(DartsMatchOptions.RecentMatchCount, visible.Count);
        Assert.Equal(60L, visible[0].Id);
        Assert.Equal(21L, visible[^1].Id);
    }

    [Fact]
    public void Une_partie_déjà_retenue_reste_proposée_même_ancienne_et_sans_doublon()
    {
        var matches = Enumerable.Range(0, 60).Select(index => Match(id: 60 - index, createdAt: 1_000L - index)).ToList();

        // 60 est dans les récentes (pas de doublon), 3 est trop ancienne (ajoutée en fin).
        var visible = DartsMatchOptions.VisibleMatches(matches, new HashSet<long> { 60L, 3L });

        Assert.Equal(41, visible.Count);
        Assert.Equal(1, visible.Count(match => match.Id == 60L));
        Assert.Equal(3L, visible[^1].Id);
    }

    [Fact]
    public void Une_partie_retenue_mais_pas_terminée_n_est_pas_proposée()
    {
        var visible = DartsMatchOptions.VisibleMatches([Match(1L, 100L, MatchStatus.InProgress)], new HashSet<long> { 1L });

        Assert.Empty(visible);
    }

    [Fact]
    public void Les_parties_sortent_de_la_plus_récente_à_la_plus_ancienne()
    {
        var visible = DartsMatchOptions.VisibleMatches([Match(1L, 100L), Match(2L, 300L), Match(3L, 200L)], None);

        Assert.Equal([2L, 3L, 1L], visible.Select(match => match.Id));
    }

    [Fact]
    public void Chaque_ligne_porte_ses_joueurs_dans_l_ordre_son_vainqueur_et_sa_coche()
    {
        IReadOnlyList<MatchEntity> visible = [Match(1L, 100L, winner: 20L), Match(2L, 50L, winner: 99L), Match(3L, 10L)];
        var playersById = new Dictionary<long, PlayerEntity> { [10L] = Player(10L, "Adrien"), [20L] = Player(20L, "Bruno") };
        var playersByMatch = new Dictionary<long, IReadOnlyList<MatchPlayerEntity>>
        {
            [1L] = [Seat(1L, 20L, 1), Seat(1L, 10L, 0), Seat(1L, 77L, 2)],
            [2L] = [Seat(2L, 10L, 0)],
        };

        var options = DartsMatchOptions.Build(visible, playersByMatch, playersById, new HashSet<long> { 1L });

        Assert.Equal(3, options.Count);

        Assert.Same(visible[0], options[0].Match);
        // Rangés par position, et le joueur supprimé (77) n'apparaît pas.
        Assert.Equal(["Adrien", "Bruno"], options[0].PlayerNames);
        Assert.Equal("Bruno", options[0].WinnerName);
        Assert.True(options[0].IsSelected);

        // Vainqueur supprimé depuis : pas de nom, pas d'erreur.
        Assert.Null(options[1].WinnerName);
        Assert.False(options[1].IsSelected);

        // Partie sans composition connue ni vainqueur.
        Assert.Empty(options[2].PlayerNames);
        Assert.Null(options[2].WinnerName);
    }

    [Fact]
    public void L_état_compte_les_parties_cochées()
    {
        var state = new OlympiadUiState
        {
            DartsMatches =
            [
                new DartsMatchOption(Match(1L, 100L), [], null, IsSelected: true),
                new DartsMatchOption(Match(2L, 90L), [], null, IsSelected: false),
                new DartsMatchOption(Match(3L, 80L), [], null, IsSelected: true),
            ],
        };

        Assert.Equal(2, state.SelectedDartsMatchCount);
    }
}
