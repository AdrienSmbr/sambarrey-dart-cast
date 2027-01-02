using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Game;

/// <summary>
/// Rejoue l'intégralité des lancers d'une partie pour en déduire l'état courant.
///
/// Tout l'état de jeu est dérivé du journal <c>throws</c> : annuler un lancer revient à
/// supprimer la dernière ligne puis à rejouer, ce qui garantit un retour arrière exact
/// pour les trois jeux et conserve l'ordre de passage défini à la création du match.
/// </summary>
public static class GameReplay
{
    private static readonly IReadOnlyDictionary<long, int> NoTeams = new Dictionary<long, int>();

    /// <param name="config">Mode de jeu, score de départ et règle de sortie.</param>
    /// <param name="players">Joueurs dans leur ordre de passage.</param>
    /// <param name="throws">Journal des lancers, dans l'ordre où ils ont été joués.</param>
    /// <param name="isCutThroat">Cricket cut-throat. Par défaut : dès qu'il y a plus de deux joueurs.</param>
    /// <param name="teamByPlayerId">Numéro d'équipe de chaque joueur ; vide ou null hors duo.</param>
    public static ReplayResult Replay(
        ReplayConfig config,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws,
        bool? isCutThroat = null,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null)
    {
        if (players.Count == 0) return new ReplayResult();

        var teams = teamByPlayerId ?? NoTeams;
        var gameType = config.GameType;

        // En duo, les coéquipiers alimentent un seul et même score : le jeu se
        // déroule entre équipes, chacun lançant à son tour dans l'ordre de passage.
        var isTeamGame = gameType.IsTeamMode() && teams.Count > 0;

        if (isTeamGame && gameType.IsCricket()) return ReplayCricketTeam(players, throws, teams);

        // Le Killer duo ne se rejoue pas comme les autres modes en équipe :
        // chacun garde son chiffre et ses vies, rien n'est mis en commun.
        // C'est donc le déroulé du Killer, avec la composition en plus :
        // elle seule décide qui soigne qui, et quand une équipe est sortie.
        if (isTeamGame && gameType.IsKiller()) return ReplayKiller(gameType, players, throws, teams);

        if (isTeamGame) return ReplayX01Team(config, players, throws, teams);

        if (gameType.IsCricket()) return ReplayCricket(players, throws, isCutThroat ?? players.Count > 2);
        if (gameType.IsKiller()) return ReplayKiller(gameType, players, throws, NoTeams);
        return ReplayX01(config, players, throws);
    }

    /// <summary>Équipe d'un joueur ; 1 par défaut pour qu'une composition incomplète ne casse rien.</summary>
    private static int TeamOf(IReadOnlyDictionary<long, int> teamByPlayerId, long playerId) =>
        teamByPlayerId.TryGetValue(playerId, out var team) ? team : 1;

    // ------------------------------------------------------------------ X01

    private static ReplayResult ReplayX01(
        ReplayConfig config,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws)
    {
        var states = new PlayerGameState[players.Count];
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            states[i] = new PlayerGameState(
                p.PlayerId, p.Name, p.AvatarColorHex, config.StartingScore, config.StartingScore);
        }

        var activeIndex = 0;
        var turnIndex = 1;
        var darts = new List<DartThrowDisplay>(3);
        string? bustMessage = null;
        long? winnerId = null;

        foreach (var t in throws)
        {
            var active = states[activeIndex];
            var outcome = EvaluateX01Throw(active.RemainingScore, t.BaseValue, t.Multiplier, config.DoubleOut);

            darts.Add(new DartThrowDisplay(t.BaseValue, t.Multiplier));
            bustMessage = outcome.BustMessage;

            if (outcome.IsWinner)
            {
                states[activeIndex] = active with { RemainingScore = 0 };
                winnerId = active.PlayerId;
                break;
            }

            var newScore = outcome.IsBust ? active.ScoreAtTurnStart : outcome.NewScore;
            var turnFinished = darts.Count >= 3 || outcome.IsBust;

            states[activeIndex] = active with
            {
                RemainingScore = newScore,
                ScoreAtTurnStart = turnFinished ? newScore : active.ScoreAtTurnStart,
            };

            if (turnFinished)
            {
                darts.Clear();
                activeIndex = (activeIndex + 1) % states.Length;
                if (activeIndex == 0) turnIndex++;
            }
        }

        return new ReplayResult
        {
            X01Players = states,
            ActivePlayerId = states[activeIndex].PlayerId,
            CurrentTurnDarts = darts,
            TurnIndex = turnIndex,
            BustMessage = bustMessage,
            WinnerId = winnerId,
        };
    }

    // -------------------------------------------------------------- X01 DUO

    /// <summary>
    /// X01 en duo : un score par équipe, alimenté par tous ses membres.
    ///
    /// Les règles ne changent pas d'un pouce (bust, double out, volée de trois
    /// fléchettes) ; seul le porteur du score passe du joueur à son équipe. La
    /// rotation, elle, reste individuelle : chacun lance à son tour.
    /// </summary>
    private static ReplayResult ReplayX01Team(
        ReplayConfig config,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        var scores = new Dictionary<int, int>();
        var scoresAtTurnStart = new Dictionary<int, int>();
        foreach (var p in players)
        {
            var team = TeamOf(teamByPlayerId, p.PlayerId);
            scores[team] = config.StartingScore;
            scoresAtTurnStart[team] = config.StartingScore;
        }

        var activeIndex = 0;
        var turnIndex = 1;
        var darts = new List<DartThrowDisplay>(3);
        string? bustMessage = null;
        long? winnerId = null;
        int? winningTeam = null;

        foreach (var t in throws)
        {
            var active = players[activeIndex];
            var team = TeamOf(teamByPlayerId, active.PlayerId);
            var outcome = EvaluateX01Throw(scores[team], t.BaseValue, t.Multiplier, config.DoubleOut);

            darts.Add(new DartThrowDisplay(t.BaseValue, t.Multiplier));
            bustMessage = outcome.BustMessage;

            if (outcome.IsWinner)
            {
                scores[team] = 0;
                winnerId = active.PlayerId;
                winningTeam = team;
                break;
            }

            var turnFinished = darts.Count >= 3 || outcome.IsBust;
            scores[team] = outcome.IsBust ? scoresAtTurnStart[team] : outcome.NewScore;
            if (turnFinished) scoresAtTurnStart[team] = scores[team];

            if (turnFinished)
            {
                darts.Clear();
                activeIndex = (activeIndex + 1) % players.Count;
                if (activeIndex == 0) turnIndex++;
            }
        }

        var states = new PlayerGameState[players.Count];
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            var team = TeamOf(teamByPlayerId, p.PlayerId);
            states[i] = new PlayerGameState(
                p.PlayerId, p.Name, p.AvatarColorHex, scores[team], scoresAtTurnStart[team]);
        }

        return new ReplayResult
        {
            X01Players = states,
            ActivePlayerId = players[activeIndex].PlayerId,
            CurrentTurnDarts = darts,
            TurnIndex = turnIndex,
            BustMessage = bustMessage,
            WinnerId = winnerId,
            WinningTeamNumber = winningTeam,
        };
    }

    /// <summary>Règles X01 partagées par le rejeu et l'aperçu temps réel.</summary>
    public static X01Outcome EvaluateX01Throw(int remainingScore, int baseValue, int multiplier, bool doubleOut)
    {
        var newScore = remainingScore - baseValue * multiplier;
        // Le double bull (D25 = 50) compte comme un double ; le simple bull (25) non.
        var finishedOnDouble = multiplier == 2;

        var isWinner = doubleOut ? newScore == 0 && finishedOnDouble : newScore == 0;
        var isBust = doubleOut
            ? newScore < 0 || newScore == 1 || (newScore == 0 && !finishedOnDouble)
            : newScore < 0;

        var bustMessage =
            !isBust ? null
            : doubleOut && newScore == 1 ? "Bust : impossible de laisser 1 en Double Out"
            : doubleOut && newScore == 0 ? "Bust : il faut finir sur un Double"
            : "Bust : score dépassé !";

        return new X01Outcome(newScore, isBust, isWinner, bustMessage);
    }

    // -------------------------------------------------------------- CRICKET

    private static ReplayResult ReplayCricket(
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws,
        bool isCutThroat)
    {
        IReadOnlyList<CricketPlayerState> states = players
            .Select(p => new CricketPlayerState(p.PlayerId, p.Name, p.AvatarColorHex))
            .ToArray();

        var activeIndex = 0;
        var turnIndex = 1;
        var darts = new List<DartThrowDisplay>(3);
        long? winnerId = null;

        foreach (var t in throws)
        {
            var (updated, winner) = CricketEngine.ProcessThrow(
                states, states[activeIndex].PlayerId, t.BaseValue, t.Multiplier, isCutThroat);
            states = updated;
            darts.Add(new DartThrowDisplay(t.BaseValue, t.Multiplier));

            if (winner is not null)
            {
                winnerId = winner;
                break;
            }

            if (darts.Count >= 3)
            {
                darts.Clear();
                activeIndex = (activeIndex + 1) % states.Count;
                if (activeIndex == 0) turnIndex++;
            }
        }

        return new ReplayResult
        {
            CricketPlayers = states,
            ActivePlayerId = states[activeIndex].PlayerId,
            CurrentTurnDarts = darts,
            TurnIndex = turnIndex,
            WinnerId = winnerId,
        };
    }

    // ---------------------------------------------------------- CRICKET DUO

    /// <summary>
    /// Cricket en duo : marques et points partagés au sein de l'équipe.
    ///
    /// Le moteur tourne sur des équipes déguisées en joueurs, ce qui évite d'y
    /// introduire une notion d'équipe : leur identifiant est négatif pour ne
    /// jamais entrer en collision avec un vrai identifiant de joueur. L'état est
    /// ensuite reprojeté sur chaque membre pour l'affichage.
    /// </summary>
    private static ReplayResult ReplayCricketTeam(
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        var teams = players.Select(p => TeamOf(teamByPlayerId, p.PlayerId)).Distinct().ToArray();
        // Le cut-throat se déclenche au-delà de deux adversaires : ici, deux équipes.
        var isCutThroat = teams.Length > 2;

        IReadOnlyList<CricketPlayerState> teamStates = teams
            .Select(team => new CricketPlayerState(
                TeamKey(team),
                $"Équipe {team}",
                players.First(p => TeamOf(teamByPlayerId, p.PlayerId) == team).AvatarColorHex))
            .ToArray();

        var activeIndex = 0;
        var turnIndex = 1;
        var darts = new List<DartThrowDisplay>(3);
        long? winnerId = null;
        int? winningTeam = null;

        foreach (var t in throws)
        {
            var active = players[activeIndex];
            var team = TeamOf(teamByPlayerId, active.PlayerId);

            var (updated, winner) = CricketEngine.ProcessThrow(
                teamStates, TeamKey(team), t.BaseValue, t.Multiplier, isCutThroat);
            teamStates = updated;
            darts.Add(new DartThrowDisplay(t.BaseValue, t.Multiplier));

            if (winner is not null)
            {
                winnerId = active.PlayerId;
                winningTeam = team;
                break;
            }

            if (darts.Count >= 3)
            {
                darts.Clear();
                activeIndex = (activeIndex + 1) % players.Count;
                if (activeIndex == 0) turnIndex++;
            }
        }

        var byTeam = new Dictionary<long, CricketPlayerState>(teamStates.Count);
        foreach (var teamState in teamStates) byTeam[teamState.PlayerId] = teamState;

        var states = new CricketPlayerState[players.Count];
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            var teamState = byTeam[TeamKey(TeamOf(teamByPlayerId, p.PlayerId))];
            states[i] = new CricketPlayerState(p.PlayerId, p.Name, p.AvatarColorHex, teamState.Score, teamState.Marks);
        }

        return new ReplayResult
        {
            CricketPlayers = states,
            ActivePlayerId = players[activeIndex].PlayerId,
            CurrentTurnDarts = darts,
            TurnIndex = turnIndex,
            WinnerId = winnerId,
            WinningTeamNumber = winningTeam,
        };
    }

    /// <summary>Identifiant d'équipe vu comme un joueur par les moteurs, jamais confondu
    /// avec un identifiant réel (toujours strictement positif en base).</summary>
    private static long TeamKey(int team) => -(long)team;

    // --------------------------------------------------------------- KILLER

    private static ReplayResult ReplayKiller(
        GameType gameType,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<ReplayThrow> throws,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        var isCompetitive = gameType.IsCompetitiveKiller();
        IReadOnlyList<KillerPlayerState> states = players
            .Select(p => new KillerPlayerState(
                p.PlayerId,
                p.Name,
                p.AvatarColorHex,
                p.KillerTargetNumber,
                // En compétitif chacun démarre déjà avec ses vies.
                Touches: isCompetitive ? KillerCompetitiveEngine.CompetitiveStartingLives : 0))
            .ToArray();

        var activeIndex = 0;
        var turnIndex = 1;
        var darts = new List<DartThrowDisplay>(3);
        long? winnerId = null;
        var eliminationOrder = new List<long>();
        var eliminationsByPlayer = new Dictionary<long, int>();

        // Phase de tirage : tant que tout le monde n'a pas son chiffre, aucun lancer n'est joué.
        if (states.All(s => s.TargetNumber != 0))
        {
            foreach (var t in throws)
            {
                var thrower = states[activeIndex].PlayerId;
                var (updated, winner) = isCompetitive
                    ? KillerCompetitiveEngine.ProcessThrow(states, thrower, t.BaseValue, t.Multiplier, teamByPlayerId)
                    : KillerEngine.ProcessThrow(states, thrower, t.BaseValue, t.Multiplier);

                // On note qui vient de sortir : c'est ce qui donne le podium en fin
                // de partie, l'ordre inverse des éliminations.
                var alreadyOut = new HashSet<long>();
                foreach (var state in states)
                {
                    if (state.IsEliminated) alreadyOut.Add(state.PlayerId);
                }
                foreach (var player in updated)
                {
                    if (!player.IsEliminated || alreadyOut.Contains(player.PlayerId)) continue;

                    eliminationOrder.Add(player.PlayerId);
                    // Personne ne se sort soi-même : aucun des deux moteurs
                    // ne peut éliminer le lanceur sur son propre chiffre, et
                    // s'en créditer serait de toute façon absurde.
                    if (player.PlayerId != thrower)
                    {
                        eliminationsByPlayer[thrower] = eliminationsByPlayer.GetValueOrDefault(thrower) + 1;
                    }
                }

                states = updated;
                darts.Add(new DartThrowDisplay(t.BaseValue, t.Multiplier));

                if (winner is not null)
                {
                    winnerId = winner;
                    break;
                }

                if (darts.Count >= 3)
                {
                    darts.Clear();
                    var next = NextAliveIndex(states, activeIndex, teamByPlayerId);
                    if (next <= activeIndex) turnIndex++;
                    activeIndex = next;
                }
            }
        }

        return new ReplayResult
        {
            KillerPlayers = states,
            ActivePlayerId = states[activeIndex].PlayerId,
            CurrentTurnDarts = darts,
            TurnIndex = turnIndex,
            WinnerId = winnerId,
            // En duo c'est l'équipe qui gagne, pas le dernier chiffre debout :
            // sans ça l'écran de victoire sacrait un joueur seul alors que son
            // coéquipier avait tenu la moitié de la partie.
            WinningTeamNumber = winnerId is { } id && teamByPlayerId.TryGetValue(id, out var winningTeam)
                ? winningTeam
                : null,
            EliminationOrder = eliminationOrder,
            EliminationsByPlayer = eliminationsByPlayer,
        };
    }

    /// <summary>
    /// Prochain lanceur, en respectant strictement l'ordre de passage.
    ///
    /// On saute un camp sorti, pas un chiffre abattu : en duo les deux joueurs
    /// continuent de lancer tant que leur équipe a une cible debout, et c'est
    /// bien l'équipe qui prend son tour. Hors duo, un camp se réduit à un joueur
    /// et la règle redevient « on saute les éliminés ».
    /// </summary>
    private static int NextAliveIndex(
        IReadOnlyList<KillerPlayerState> players,
        int fromIndex,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        for (var step = 1; step <= players.Count; step++)
        {
            var candidate = (fromIndex + step) % players.Count;
            if (KillerCompetitiveEngine.IsCampAlive(players, players[candidate].PlayerId, teamByPlayerId))
            {
                return candidate;
            }
        }
        return fromIndex;
    }
}
