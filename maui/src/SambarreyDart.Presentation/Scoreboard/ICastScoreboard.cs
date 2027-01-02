using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// La télé, vue depuis les écrans : la trouver, s'y connecter, y envoyer la partie.
/// Aucune méthode ne lève d'exception : sans télé, la partie reste jouable telle quelle.
/// </summary>
public interface ICastScoreboard
{
    CastConnectionState State { get; }

    bool IsConnected { get; }

    /// <summary>Nom de la télé visée par la dernière connexion.</summary>
    string? DeviceName { get; }

    /// <summary>Dernière télé utilisée, à proposer en premier ; null si aucune.</summary>
    CastDevice? LastDevice { get; }

    /// <summary>Levé quand l'état de la liaison change ; peut l'être hors du thread d'affichage.</summary>
    event Action? Changed;

    /// <summary>Cherche les télés du réseau pendant quelques secondes.</summary>
    Task<IReadOnlyList<CastDevice>> DiscoverAsync(IProgress<CastDevice>? progress = null, CancellationToken cancellationToken = default);

    Task<bool> ConnectAsync(CastDevice device);

    /// <summary>
    /// Au lancement de l'app : reprend la dernière télé si elle affiche encore nos scores. Une télé éteinte ou
    /// passée à autre chose est laissée tranquille, sans erreur.
    /// </summary>
    Task RejoinAsync();

    Task DisconnectAsync();

    /// <summary>Affiche cet état, et le garde pour une télé qui se connecterait plus tard.</summary>
    void Send(ScoreboardUiState state, CastEvent? gameEvent = null);

    /// <summary>Rend son écran d'attente à la télé.</summary>
    void Release();
}

/// <summary>Animation plein écran à déclencher sur la télé, en plus de l'état courant.</summary>
public abstract record CastEvent(string Player)
{
    public sealed record BecameKiller(string Player) : CastEvent(Player);

    public sealed record Eliminated(string Player) : CastEvent(Player);

    /// <param name="IsKing">Vrai quand le roi l'emporte : la règle vit ici, la télé n'en connaît aucune.</param>
    public sealed record Victory(string Player, string Subtitle = "", bool IsKing = false) : CastEvent(Player);
}
