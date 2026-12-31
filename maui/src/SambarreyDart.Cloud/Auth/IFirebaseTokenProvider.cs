namespace SambarreyDart.Cloud.Auth;

/// <summary>Fournit le jeton d'identité Firebase à joindre aux écritures Firestore.</summary>
public interface IFirebaseTokenProvider
{
    /// <summary>
    /// Un jeton d'identité valide : celui en cache s'il n'a pas expiré, sinon un jeton rafraîchi,
    /// sinon celui d'un nouvel utilisateur anonyme.
    /// </summary>
    /// <exception cref="FirebaseAuthException">L'authentification n'a pas abouti.</exception>
    Task<string> GetIdTokenAsync(CancellationToken ct = default);

    /// <summary>
    /// Oublie l'utilisateur courant (jeton en cache et refresh token conservé) : le prochain
    /// <see cref="GetIdTokenAsync"/> inscrira un nouvel utilisateur anonyme. À appeler quand
    /// Firestore refuse le jeton (401).
    /// </summary>
    Task ResetAsync(CancellationToken ct = default);
}
