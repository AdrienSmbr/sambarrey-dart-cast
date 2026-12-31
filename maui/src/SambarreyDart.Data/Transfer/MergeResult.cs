namespace SambarreyDart.Data.Transfer;

/// <summary>
/// Bilan chiffré d'un import par fusion. En cas d'échec, <see cref="Error"/> dit pourquoi, rien n'a
/// été écrit et tous les compteurs sont à zéro.
/// </summary>
public sealed record MergeResult
{
    /// <summary>Joueurs absents de cette base, créés par la fusion.</summary>
    public int PlayersCreated { get; init; }

    /// <summary>Joueurs retrouvés ici sous le même nom (casse, accents et espaces ignorés).</summary>
    public int PlayersMatched { get; init; }

    public int MatchesAdded { get; init; }

    /// <summary>Parties déjà présentes (même date de création, même mode, mêmes joueurs), non réimportées.</summary>
    public int MatchesSkipped { get; init; }

    public int ThrowsAdded { get; init; }
    public int OlympiadsAdded { get; init; }
    public int OlympiadsSkipped { get; init; }
    public int TrainingSessionsAdded { get; init; }
    public int TrainingSessionsSkipped { get; init; }

    /// <summary>Raison de l'échec, ou null si la fusion a réussi.</summary>
    public string? Error { get; init; }

    public bool IsSuccess => Error is null;

    /// <summary>Le bilan en une phrase, prêt à afficher.</summary>
    public string Message =>
        Error is not null
            ? $"Fusion impossible : {Error}"
            : $"Fusion terminée : {PlayersCreated} joueur(s) créé(s), {PlayersMatched} rapproché(s) ; "
              + $"{MatchesAdded} partie(s) ajoutée(s), {MatchesSkipped} déjà présente(s) ; "
              + $"{ThrowsAdded} lancer(s) ; "
              + $"{OlympiadsAdded} olympiade(s) ajoutée(s), {OlympiadsSkipped} déjà présente(s) ; "
              + $"{TrainingSessionsAdded} séance(s) d'entraînement ajoutée(s), {TrainingSessionsSkipped} déjà présente(s).";

    public static MergeResult Failure(string error) => new() { Error = error };
}
