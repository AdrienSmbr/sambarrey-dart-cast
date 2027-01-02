namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Ce qu'a donné une publication. Tout y revient, panne comprise : publier le classement ne lève
/// jamais d'exception, Firebase mal configuré ou hors ligne ne doit jamais empêcher de jouer.
/// </summary>
public sealed record PublishResult
{
    private PublishResult(PublishStatus status)
    {
        Status = status;
    }

    public PublishStatus Status { get; }

    /// <summary>Explication lisible, pour le journal ou l'écran de réglages. Absent quand tout va bien.</summary>
    public string? Message { get; private init; }

    /// <summary>Somme des <c>gamesPlayed</c> du classement local qu'on voulait publier.</summary>
    public long? LocalGamesPlayed { get; private init; }

    /// <summary>
    /// Somme des <c>gamesPlayed</c> du classement en ligne lu avant d'écrire ; absent si la lecture
    /// n'a pas eu lieu (publication forcée) ou si le document n'existait pas.
    /// </summary>
    public long? RemoteGamesPlayed { get; private init; }

    /// <summary>Horodatage serveur de l'écriture, quand elle a eu lieu et que le serveur l'a renvoyé.</summary>
    public DateTimeOffset? CommitTime { get; private init; }

    /// <summary>Version du document écrit (voir <see cref="LeaderboardPublisher.LastVersion"/>).</summary>
    public string? Version { get; init; }

    public bool IsPublished => Status == PublishStatus.Published;

    public static PublishResult Published(long localGamesPlayed, long? remoteGamesPlayed, DateTimeOffset? commitTime) =>
        new(PublishStatus.Published)
        {
            LocalGamesPlayed = localGamesPlayed,
            RemoteGamesPlayed = remoteGamesPlayed,
            CommitTime = commitTime,
        };

    public static PublishResult SkippedRemoteIsRicher(long localGamesPlayed, long remoteGamesPlayed) =>
        new(PublishStatus.SkippedRemoteIsRicher)
        {
            LocalGamesPlayed = localGamesPlayed,
            RemoteGamesPlayed = remoteGamesPlayed,
            Message = $"Classement en ligne plus riche ({remoteGamesPlayed} parties) que le classement local "
                + $"({localGamesPlayed} parties) : rien n'a été écrit.",
        };

    public static PublishResult Offline(string message) => new(PublishStatus.Offline) { Message = message };

    public static PublishResult Unauthorized(string message) => new(PublishStatus.Unauthorized) { Message = message };

    public static PublishResult Failed(string message) => new(PublishStatus.Failed) { Message = message };
}
