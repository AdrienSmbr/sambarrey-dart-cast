using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SambarreyDart.Domain.Common;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// Traduit l'état d'affichage en message pour la télé.
///
/// C'est un contrat avec la page receiver, déjà en ligne : renommer ou retirer un champ ici casse la
/// télé en silence. L'app envoie un instantané complet, la télé ne calcule rien.
/// </summary>
public static class CastPayload
{
    // La page lit le message par JSON.parse : inutile d'échapper les accents.
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Ramène la page à son écran d'attente.</summary>
    public const string Reset = "{\"type\":\"reset\"}";

    public static string State(ScoreboardUiState state, CastEvent? gameEvent = null)
    {
        var mode = state.GameType.IsCricket() ? "cricket" : state.GameType.IsKiller() ? "killer" : "x01";

        var buffer = new ArrayBufferWriter<byte>(4096);
        using (var json = new Utf8JsonWriter(buffer, Options))
        {
            json.WriteStartObject();
            json.WriteString("type", "state");
            json.WriteString("mode", mode);
            json.WriteString("matchTitle", state.MatchTitle);
            json.WriteNumber("turnIndex", state.TurnIndex);
            json.WriteBoolean("isCompetitive", state.GameType.IsCompetitiveKiller());
            json.WriteNumber("activePlayerId", state.ActivePlayerId);
            // En duo : l'équipe, sa couleur et son numéro (« Équipe 2 » donnerait un « É » à toutes les pastilles).
            json.WriteString("activePlayerName", state.ActiveTurnName);
            json.WriteString("activePlayerInitial", state.ActiveTurnInitial);
            WriteNullable(json, "activeTeamNumber", state.ActiveTeamNumber);
            json.WriteString("activePlayerColor", ColorHex.WebColor(state.ActiveTurnColorHex));
            WriteNullable(json, "activePlayerRemainingScore", state.ActivePlayerRemainingScore);

            json.WriteStartArray("checkout");
            foreach (var option in state.CheckoutOptions) json.WriteStringValue(option);
            json.WriteEndArray();

            json.WriteString("bustMessage", state.BustMessage);

            json.WriteStartArray("currentDarts");
            foreach (var dart in state.CurrentTurnDarts)
            {
                json.WriteStartObject();
                json.WriteString("label", dart.BaseValue == 0 ? "RATÉ" : dart.Text);
                json.WriteNumber("points", dart.Points);
                json.WriteEndObject();
            }

            json.WriteEndArray();

            json.WriteStartArray("players");
            if (state.TeamNumbers.Count > 0) WriteTeams(json, state);
            else WritePlayers(json, state);
            json.WriteEndArray();

            if (state.GameType.IsCricket())
            {
                json.WriteStartArray("cricketTargets");
                foreach (var target in CricketEngine.TargetNumbers) json.WriteNumberValue(target);
                json.WriteEndArray();
            }

            if (gameEvent is not null) WriteEvent(json, gameEvent);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WritePlayers(Utf8JsonWriter json, ScoreboardUiState state)
    {
        void WriteIdentity(long id, string name, string colorHex)
        {
            json.WriteStartObject();
            json.WriteNumber("id", id);
            json.WriteString("name", name);
            json.WriteString("color", ColorHex.WebColor(colorHex));
            json.WriteBoolean("isActive", id == state.ActivePlayerId);
        }

        if (state.GameType.IsCricket())
        {
            foreach (var player in state.CricketPlayers)
            {
                WriteIdentity(player.PlayerId, player.Name, player.AvatarColorHex);
                WriteCricket(json, player);
                json.WriteEndObject();
            }
        }
        else if (state.GameType.IsKiller())
        {
            foreach (var player in state.KillerPlayers)
            {
                WriteIdentity(player.PlayerId, player.Name, player.AvatarColorHex);
                json.WriteNumber("targetNumber", player.TargetNumber);
                // Des barres au Killer, des vies en compétitif : la page choisit selon le mode.
                json.WriteNumber("touches", player.Touches);
                json.WriteNumber("lives", player.Touches);
                json.WriteBoolean("isKiller", player.IsKiller);
                json.WriteBoolean("isEliminated", player.IsEliminated);
                json.WriteEndObject();
            }
        }
        else
        {
            foreach (var player in state.X01Players)
            {
                WriteIdentity(player.PlayerId, player.Name, player.AvatarColorHex);
                json.WriteNumber("score", player.RemainingScore);
                // Facultatifs : absents tant que le joueur n'a pas fini de volée.
                if (state.AverageByPlayerId.TryGetValue(player.PlayerId, out var average)) json.WriteNumber("average", Math.Round(average, 1));
                if (state.LastTurnByPlayerId.TryGetValue(player.PlayerId, out var lastTurn)) json.WriteNumber("lastTurn", lastTurn);
                json.WriteEndObject();
            }
        }
    }

    /// <summary>
    /// En duo, une carte par équipe et ses joueurs en sous-liste. Aucun membre n'est désigné comme
    /// lanceur : l'équipe décide sur le moment qui lance.
    /// </summary>
    private static void WriteTeams(Utf8JsonWriter json, ScoreboardUiState state)
    {
        foreach (var teamNumber in state.TeamNumbers)
        {
            bool IsMember(long playerId) =>
                state.TeamByPlayerId.TryGetValue(playerId, out var team) && team == teamNumber;

            json.WriteStartObject();
            // Négatif : une équipe n'est pas un joueur, dont l'identifiant est toujours positif.
            json.WriteNumber("id", -(long)teamNumber);
            json.WriteString("name", TeamPalette.LabelOf(teamNumber));
            json.WriteString("color", ColorHex.WebColor(TeamPalette.ColorOf(teamNumber)));
            json.WriteBoolean("isActive", IsMember(state.ActivePlayerId));

            json.WriteStartArray("members");
            if (state.GameType.IsKiller())
            {
                foreach (var player in state.KillerPlayers.Where(p => IsMember(p.PlayerId)))
                {
                    // Chiffre et vies restent attachés au joueur ; l'équipe n'en donne que le total.
                    WriteMember(json, player.PlayerId, player.Name, player.AvatarColorHex);
                    json.WriteNumber("targetNumber", player.TargetNumber);
                    json.WriteNumber("lives", player.Touches);
                    json.WriteBoolean("isEliminated", player.IsEliminated);
                    json.WriteEndObject();
                }
            }
            else
            {
                foreach (var (id, name, colorHex) in state.Roster().Where(p => IsMember(p.Id)))
                {
                    WriteMember(json, id, name, colorHex);
                    json.WriteEndObject();
                }
            }

            json.WriteEndArray();

            // Au X01 et au Cricket, le score de l'équipe est recopié sur chaque membre : le premier fait foi.
            if (state.GameType.IsCricket())
            {
                WriteCricket(json, state.CricketPlayers.First(p => IsMember(p.PlayerId)));
            }
            else if (state.GameType.IsKiller())
            {
                var members = state.KillerPlayers.Where(p => IsMember(p.PlayerId)).ToList();
                json.WriteBoolean("isEliminated", members.All(p => p.IsEliminated));
                json.WriteNumber("lives", members.Sum(p => p.Touches));
            }
            else
            {
                json.WriteNumber("score", state.X01Players.First(p => IsMember(p.PlayerId)).RemainingScore);
            }

            json.WriteEndObject();
        }
    }

    private static void WriteMember(Utf8JsonWriter json, long id, string name, string colorHex)
    {
        json.WriteStartObject();
        json.WriteNumber("id", id);
        json.WriteString("name", name);
        json.WriteString("color", ColorHex.WebColor(colorHex));
    }

    private static void WriteCricket(Utf8JsonWriter json, CricketPlayerState player)
    {
        json.WriteNumber("score", player.Score);
        json.WriteStartObject("marks");
        foreach (var target in CricketEngine.TargetNumbers) json.WriteNumber(target.ToString(), player.MarksOf(target));
        json.WriteEndObject();
    }

    private static void WriteEvent(Utf8JsonWriter json, CastEvent gameEvent)
    {
        json.WriteStartObject("event");
        json.WriteString("player", gameEvent.Player);
        switch (gameEvent)
        {
            case CastEvent.BecameKiller:
                json.WriteString("kind", "becameKiller");
                break;
            case CastEvent.Eliminated:
                json.WriteString("kind", "eliminated");
                break;
            case CastEvent.Victory victory:
                json.WriteString("kind", "victory");
                json.WriteString("subtitle", victory.Subtitle);
                json.WriteBoolean("isKing", victory.IsKing);
                break;
        }

        json.WriteEndObject();
    }

    private static void WriteNullable(Utf8JsonWriter json, string name, int? value)
    {
        if (value is { } number) json.WriteNumber(name, number);
        else json.WriteNull(name);
    }
}
