using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Setup;

namespace SambarreyDart.Presentation.Tests.Setup;

public sealed class GameSetupStateTests
{
    private readonly GameSetupState _setup = new(new Random(1));

    private readonly Dictionary<long, PlayerEntity> _players =
        Enumerable.Range(1, 6).ToDictionary(id => (long)id, id => new PlayerEntity { Id = id, Name = $"J{id}" });

    private void Select(params long[] ids)
    {
        foreach (var id in ids) _setup.Toggle(id);
    }

    [Fact]
    public void Les_variantes_donnent_le_bon_type_de_partie()
    {
        Assert.Equal(GameType.X01_301, _setup.GameType);
        _setup.StartingScore = 501;
        Assert.Equal(GameType.X01_501, _setup.GameType);
        _setup.StartingScore = 701;
        Assert.Equal(GameType.X01_501, _setup.GameType);
        Assert.Equal("701", _setup.Label);

        _setup.SetDuo(true);
        Assert.Equal(GameType.X01Team, _setup.GameType);
        Assert.Equal("701 duo", _setup.Label);
        _setup.SelectFamily(GameFamily.Cricket);
        Assert.Equal(GameType.CricketTeam, _setup.GameType);
    }

    [Fact]
    public void Au_killer_le_duo_suppose_le_competitif()
    {
        _setup.SetDuo(true);
        _setup.SelectFamily(GameFamily.Killer);
        Assert.Equal(GameType.KillerCompetitiveTeam, _setup.GameType);

        _setup.SetDuo(false);
        Assert.Equal(GameType.KillerCompetitive, _setup.GameType);

        _setup.SetDuo(true);
        _setup.SetCompetitive(false);
        Assert.Equal(GameType.Killer, _setup.GameType);
        _setup.SetCompetitive(true);
        Assert.Equal(GameType.KillerCompetitive, _setup.GameType);
    }

    [Fact]
    public void L_ordre_suit_la_selection_puis_les_deplacements()
    {
        Select(3, 1, 5);
        Assert.Equal(2, _setup.PositionOf(1));
        Assert.Equal(0, _setup.PositionOf(2));

        _setup.MovePlayer(2, 0);
        _setup.MovePlayer(0, -1);
        Assert.Equal([5L, 3, 1], _setup.PlayOrder(_players));

        _setup.Toggle(3);
        Assert.Equal([5L, 1], _setup.PlayOrder(_players));
    }

    [Fact]
    public void En_duo_les_equipes_alternent()
    {
        _setup.SetDuo(true);
        Select(1, 2, 3, 4, 5);
        Assert.Equal([1L, 2, 3, 4, 5], _setup.PlayOrder(_players));

        _setup.MoveTeam(1, 0);
        Assert.Equal([2, 1], _setup.Lineups(_players).Select(lineup => lineup.TeamNumber));
        Assert.Equal([2L, 1, 4, 3, 5], _setup.PlayOrder(_players));
    }

    [Fact]
    public void Un_joueur_change_d_equipe_par_etapes_ou_directement()
    {
        Select(1, 2, 3, 4);
        _setup.ChangeTeamCount(4);
        _setup.CycleTeam(1);
        Assert.Equal(2, _setup.TeamByPlayerId[1]);
        _setup.AssignTeam(1, 4);
        Assert.Equal(4, _setup.TeamByPlayerId[1]);
        _setup.CycleTeam(1);
        Assert.Equal(1, _setup.TeamByPlayerId[1]);

        _setup.AssignTeam(1, 5);
        _setup.AssignTeam(6, 2);
        Assert.Equal(1, _setup.TeamByPlayerId[1]);
        Assert.False(_setup.TeamByPlayerId.ContainsKey(6));
    }

    [Fact]
    public void Reduire_le_nombre_d_equipes_ne_perd_personne()
    {
        _setup.ChangeTeamCount(3);
        Select(1, 2, 3, 4, 5, 6);
        _setup.ChangeTeamCount(2);
        Assert.Equal(6, _setup.Lineups(_players).Sum(lineup => lineup.Members.Count));
        _setup.ChangeTeamCount(99);
        Assert.Equal(GameSetupState.MaxTeams, _setup.TeamCount);
    }

    [Fact]
    public void Le_tirage_au_sort_equilibre_les_equipes()
    {
        Select(1, 2, 3, 4, 5, 6);
        _setup.ChangeTeamCount(4);
        _setup.AssignRandomTeams();
        Assert.Equal([1, 1, 2, 2], _setup.Lineups(_players).Select(lineup => lineup.Members.Count).Order());
    }

    [Fact]
    public void Un_joueur_supprime_quitte_la_selection()
    {
        Select(1, 2, 3);
        _players.Remove(2);
        _setup.KeepOnly(_players);
        Assert.Equal([1L, 3], _setup.SelectedIds);
        Assert.False(_setup.TeamByPlayerId.ContainsKey(2));
    }
}
