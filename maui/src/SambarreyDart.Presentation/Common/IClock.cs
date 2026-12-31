namespace SambarreyDart.Presentation.Common;

/// <summary>Heure courante, injectée pour que les ViewModels restent testables.</summary>
public interface IClock
{
    /// <summary>Millisecondes écoulées depuis le 1er janvier 1970 UTC.</summary>
    long NowMs { get; }
}

/// <summary>L'horloge de l'appareil.</summary>
public sealed class SystemClock : IClock
{
    public static SystemClock Instance { get; } = new();

    public long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}
