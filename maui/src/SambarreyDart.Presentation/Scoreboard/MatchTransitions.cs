using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// Ce qui change entre deux états de la partie : alerte du Killer, sons, animation de la télé.
/// Fonctions pures ; un état précédent absent (ouverture, annulation) ne produit ni alerte ni changement de tour.
/// </summary>
internal static class MatchTransitions
{
    public static KillerAlert? DetectKillerAlert(
        ReplayResult? previous, ReplayResult result, GameType gameType, IReadOnlyDictionary<long, int> teams)
    {
        if (previous is null || result.KillerPlayers.Count == 0) return null;

        // Le lancer qui sort le dernier adversaire gagne aussi la partie : c'est la victoire qu'on
        // retient, sinon deux fenêtres et deux bruitages se superposeraient.
        if (result.WinnerId is not null) return null;

        foreach (var player in result.KillerPlayers)
        {
            var before = previous.KillerPlayers.FirstOrDefault(p => p.PlayerId == player.PlayerId);
            if (before is null) continue;

            if (!before.IsEliminated && player.IsEliminated)
            {
                if (!teams.TryGetValue(player.PlayerId, out var team)) return new KillerAlert.Eliminated(player.Name);

                // En duo, un chiffre tombé n'élimine personne : son joueur lance toujours.
                // Seule la sortie de l'équipe entière s'annonce.
                var teamIsOut = result.KillerPlayers
                    .Where(p => teams.TryGetValue(p.PlayerId, out var other) && other == team)
                    .All(p => p.IsEliminated);
                if (teamIsOut) return new KillerAlert.Eliminated(TeamPalette.LabelOf(team));
                continue;
            }

            // Le Killer compétitif n'a pas de statut de tueur, duo compris.
            if (!gameType.IsCompetitiveKiller() && !before.IsKiller && player.IsKiller)
            {
                return new KillerAlert.BecameKiller(player.Name);
            }
        }

        return null;
    }

    /// <summary>Ajoute à <paramref name="sounds"/> ce que fait entendre le passage d'un état à l'autre, dans l'ordre.</summary>
    public static void AddSounds(
        List<GameSoundEvent> sounds,
        ReplayResult? previous,
        ReplayResult result,
        KillerAlert? alert,
        IReadOnlyDictionary<long, int> teams,
        IReadOnlyDictionary<long, PlayerEntity> playersById)
    {
        switch (alert)
        {
            case KillerAlert.BecameKiller killer:
                sounds.Add(new GameSoundEvent.BecameKiller(killer.PlayerName));
                break;
            case KillerAlert.Eliminated eliminated:
                sounds.Add(new GameSoundEvent.Eliminated(eliminated.PlayerName));
                break;
        }

        if (result.WinnerId is { } winnerId && previous?.WinnerId is null && TurnNameOf(result, winnerId, teams) is { } winner)
        {
            sounds.Add(new GameSoundEvent.Victory(winner));
            return;
        }

        if (previous is null || previous.ActivePlayerId == result.ActivePlayerId) return;

        // On commente la volée qui vient de finir, puis on annonce le suivant.
        if (TurnNameOf(previous, previous.ActivePlayerId, teams) is { } finished)
        {
            var scored = ScoredInTurn(previous, result);
            sounds.Add(new GameSoundEvent.TurnFinished(finished, scored, WasEmpty: scored == 0));
        }

        if (TurnNameOf(result, result.ActivePlayerId, teams) is not { } next) return;

        // La phrase personnalisée est celle d'un joueur : elle n'a pas de sens pour une équipe.
        var phrase = !teams.ContainsKey(result.ActivePlayerId) && playersById.TryGetValue(result.ActivePlayerId, out var player)
            ? player.TurnAnnouncement?.Trim()
            : null;
        sounds.Add(new GameSoundEvent.TurnStarted(next, string.IsNullOrEmpty(phrase) ? null : phrase));
    }

    /// <summary>
    /// L'animation accompagne la seule transition qui vient de se produire, pour que la télé ne la
    /// rejoue pas à chaque fléchette suivante.
    /// </summary>
    public static CastEvent? DetectCastEvent(
        ReplayResult? previous, ReplayResult result, KillerAlert? alert, ScoreboardUiState state)
    {
        if (result.WinnerId is not null && previous?.WinnerId is null)
        {
            var members = state.WinningTeamMemberNames();
            var winnerName = state.Winner?.Name ?? "";

            // En duo, il suffit que le roi soit dans l'équipe : il n'a pas besoin d'avoir lancé la dernière fléchette.
            return members.Count > 0
                ? new CastEvent.Victory(
                    TeamPalette.LabelOf(state.WinningTeamNumber ?? 0), string.Join(" + ", members), members.Any(King.IsKing))
                : new CastEvent.Victory(winnerName, IsKing: King.IsKing(winnerName));
        }

        return alert switch
        {
            KillerAlert.BecameKiller killer => new CastEvent.BecameKiller(killer.PlayerName),
            KillerAlert.Eliminated eliminated => new CastEvent.Eliminated(eliminated.PlayerName),
            _ => null,
        };
    }

    /// <summary>Total marqué au X01, nombre d'impacts utiles ailleurs.</summary>
    private static int ScoredInTurn(ReplayResult previous, ReplayResult result)
    {
        if (previous.X01Players.Count == 0) return previous.CurrentTurnDarts.Count(dart => dart.BaseValue != 0);

        var before = previous.X01Players.FirstOrDefault(p => p.PlayerId == previous.ActivePlayerId);
        var after = result.X01Players.FirstOrDefault(p => p.PlayerId == previous.ActivePlayerId);
        return before is null || after is null ? 0 : Math.Max(0, before.ScoreAtTurnStart - after.RemainingScore);
    }

    /// <summary>En duo c'est l'équipe qu'on annonce : elle décide sur le moment lequel de ses joueurs lance.</summary>
    private static string? TurnNameOf(ReplayResult result, long playerId, IReadOnlyDictionary<long, int> teams) =>
        teams.TryGetValue(playerId, out var team) ? TeamPalette.LabelOf(team) : NameOf(result, playerId);

    private static string? NameOf(ReplayResult result, long playerId) =>
        result.X01Players.FirstOrDefault(p => p.PlayerId == playerId)?.Name
        ?? result.CricketPlayers.FirstOrDefault(p => p.PlayerId == playerId)?.Name
        ?? result.KillerPlayers.FirstOrDefault(p => p.PlayerId == playerId)?.Name;
}
