using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Players;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Setup;

public enum FirstLaunchStep { Hidden, Searching, Found, Offline, NotFound, Failed, Creating }

/// <summary>Un joueur de l'ancien classement, prêt à être créé.</summary>
public sealed record ProposedPlayer(string Name, string ColorHex);

/// <summary>
/// Premier lancement : propose de créer les joueurs de l'ancien classement en ligne. Lecture seule, rien
/// n'est jamais publié d'ici.
/// </summary>
/// <param name="publisher">Résolu hors du thread d'affichage, à la première recherche seulement.</param>
public sealed class FirstLaunch(Func<ILeaderboardPublisher> publisher, ArchivedLeaderboard archive, IKeyValueStore store)
{
    /// <summary>« Commencer sans » vaut pour les lancements suivants aussi.</summary>
    private const string DeclinedKey = "first_launch_declined";

    private int _searchVersion;

    /// <summary>Peut être levé hors du thread d'affichage.</summary>
    public event Action? Changed;

    public FirstLaunchStep Step { get; private set; } = FirstLaunchStep.Hidden;

    public IReadOnlyList<ProposedPlayer> Players { get; private set; } = [];

    /// <summary>À appeler quand la base vient d'être lue.</summary>
    public void OnPlayersLoaded(int playerCount)
    {
        if (playerCount > 0)
        {
            // Des joueurs sont arrivés par ailleurs (import d'une base, onglet Joueurs) : plus rien à proposer.
            if (Step != FirstLaunchStep.Hidden) Hide();
        }
        else if (Step == FirstLaunchStep.Hidden && !store.GetBool(DeclinedKey, false))
        {
            _ = SearchAsync();
        }
    }

    /// <summary>Lit l'ancien classement. Sert aussi à réessayer.</summary>
    public async Task SearchAsync()
    {
        if (Step is FirstLaunchStep.Searching or FirstLaunchStep.Creating) return;
        var version = ++_searchVersion;
        SetStep(FirstLaunchStep.Searching);

        var result = await Task.Run(() => publisher().TryFetchAsync());
        if (version != _searchVersion) return;

        if (result is { Status: FetchStatus.Found, Leaderboard: { } leaderboard })
        {
            archive.Store(leaderboard);
            Players = PlayersOf(leaderboard);
        }
        SetStep(result.Status switch
        {
            FetchStatus.Found when Players.Count > 0 => FirstLaunchStep.Found,
            FetchStatus.Found or FetchStatus.NotFound => FirstLaunchStep.NotFound,
            FetchStatus.Offline => FirstLaunchStep.Offline,
            _ => FirstLaunchStep.Failed,
        });
    }

    /// <summary>
    /// Crée les joueurs proposés, sauf ceux que la base connaît déjà. L'étape reste
    /// <see cref="FirstLaunchStep.Creating"/> jusqu'à <see cref="OnPlayersLoaded"/> : l'écran passe ainsi
    /// directement à la liste des joueurs.
    /// </summary>
    public async Task CreatePlayersAsync(DartRepository repository)
    {
        if (Step != FirstLaunchStep.Found) return;
        SetStep(FirstLaunchStep.Creating);
        try
        {
            var known = (await repository.GetAllPlayersAsync())
                .GroupBy(player => PlayerNames.Normalize(player.Name), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            foreach (var player in Players)
            {
                // Compté par nom : deux homonymes de l'ancien classement donnent bien deux joueurs.
                var name = PlayerNames.Normalize(player.Name);
                if (known.TryGetValue(name, out var count) && count > 0) known[name] = count - 1;
                else await repository.InsertPlayerAsync(player.Name, player.ColorHex);
            }
        }
        catch
        {
            SetStep(FirstLaunchStep.Found);
            throw;
        }
    }

    /// <summary>« Commencer sans » : ne repropose plus rien de lui-même.</summary>
    public void Decline()
    {
        store.SetBool(DeclinedKey, true);
        Hide();
    }

    private void Hide()
    {
        _searchVersion++;
        SetStep(FirstLaunchStep.Hidden);
    }

    private void SetStep(FirstLaunchStep step)
    {
        Step = step;
        Changed?.Invoke();
    }

    private static List<ProposedPlayer> PlayersOf(RemoteLeaderboard leaderboard)
    {
        var seen = new HashSet<(string, string?)>();
        var players = new List<ProposedPlayer>(leaderboard.Players.Count);
        foreach (var fields in leaderboard.Players)
        {
            if (!fields.TryGetValue("name", out var value) || value is not string name) continue;
            var key = PlayerNames.Normalize(name);
            var color = fields.TryGetValue("avatarColorHex", out var hex) ? hex as string : null;
            // Même nom et même couleur : un doublon. Même nom seulement : deux personnes, on garde les deux.
            if (key.Length == 0 || !seen.Add((key, color?.ToUpperInvariant()))) continue;
            players.Add(new ProposedPlayer(name.Trim(), StoredColor(color, players.Count)));
        }
        return players;
    }

    /// <summary>Le classement publie du <c>#RRGGBB</c> ; la base stocke <c>#AARRGGBB</c>.</summary>
    private static string StoredColor(string? hex, int index) =>
        Common.ColorMath.TryParseHex(hex, out var color)
            ? (color with { A = 0xFF }).ToHex()
            : AvatarColors.All[index * 5 % AvatarColors.All.Count];
}
