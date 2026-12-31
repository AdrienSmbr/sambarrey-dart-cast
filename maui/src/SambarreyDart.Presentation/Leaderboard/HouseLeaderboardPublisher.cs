using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Leaderboard;

/// <summary>
/// Protège le classement de la maison tant que cet appareil n'en a pas repris les parties.
///
/// Comparer les totaux ne suffit pas : une base neuve finirait, au bout d'une cinquantaine de parties, par
/// dépasser l'ancien classement et l'effacer. Un appareil ne publie donc que s'il a importé de vraies
/// parties, ou s'il est à l'origine du classement en ligne.
/// </summary>
public sealed class HouseLeaderboardPublisher(
    ILeaderboardPublisher inner, ArchivedLeaderboard archive, IKeyValueStore store) : ILeaderboardPublisher
{
    private const string OwnerKey = "leaderboard_owner";

    public async Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default)
    {
        if (!force && !archive.IsSuperseded && !store.GetBool(OwnerKey, false))
        {
            var remote = await inner.TryFetchAsync(ct).ConfigureAwait(false);
            switch (remote.Status)
            {
                case FetchStatus.Found when remote.Leaderboard!.Players.Count > 0:
                    return PublishResult.SkippedRemoteIsRicher(
                        LeaderboardTotals.GamesPlayed(players), remote.Leaderboard.TotalGamesPlayed);
                case FetchStatus.Offline:
                    return PublishResult.Offline(remote.Message ?? "Hors ligne.");
                case FetchStatus.Failed:
                    return PublishResult.Failed(remote.Message ?? "Lecture du classement en ligne échouée.");
            }
        }

        var result = await inner.PublishAsync(players, force, ct).ConfigureAwait(false);
        if (result.IsPublished) store.SetBool(OwnerKey, true);
        return result;
    }

    public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => inner.FetchAsync(ct);

    public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) => inner.TryFetchAsync(ct);
}
