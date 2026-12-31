namespace SambarreyDart.Cloud.Auth;

/// <summary>
/// Stockage durable du refresh token de l'utilisateur anonyme. L'app fournit l'implémentation
/// (stockage sécurisé ou préférences) : sans lui, chaque lancement créerait un nouvel utilisateur
/// anonyme dans le projet Firebase.
/// </summary>
public interface ITokenStore
{
    /// <summary>Le refresh token conservé, ou <c>null</c> s'il n'y en a pas encore.</summary>
    Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default);

    /// <summary>Conserve le refresh token ; <c>null</c> efface celui qui était conservé.</summary>
    Task SaveRefreshTokenAsync(string? refreshToken, CancellationToken ct = default);
}
