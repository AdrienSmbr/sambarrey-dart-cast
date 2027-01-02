namespace SambarreyDart.Cloud.Auth;

/// <summary>
/// Stockage en mémoire : suffisant pour les tests et comme repli, mais le jeton est perdu à la
/// fermeture de l'app (un nouvel utilisateur anonyme est alors créé au lancement suivant).
/// </summary>
public sealed class InMemoryTokenStore : ITokenStore
{
    private string? _refreshToken;

    public InMemoryTokenStore(string? refreshToken = null) => _refreshToken = refreshToken;

    /// <summary>Le jeton actuellement conservé (lecture directe, pour les tests et le diagnostic).</summary>
    public string? RefreshToken => Volatile.Read(ref _refreshToken);

    public Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default) =>
        Task.FromResult(Volatile.Read(ref _refreshToken));

    public Task SaveRefreshTokenAsync(string? refreshToken, CancellationToken ct = default)
    {
        Volatile.Write(ref _refreshToken, refreshToken);
        return Task.CompletedTask;
    }
}
