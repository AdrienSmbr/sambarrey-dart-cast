namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// File d'attente stricte des écritures d'une partie : chacune part quand la précédente est finie,
/// hors du thread d'affichage, et l'échec de l'une n'empêche pas les suivantes.
///
/// Une seule file pour toute l'app : quitter une partie puis la rouvrir aussitôt crée un autre
/// ViewModel, qui doit attendre les écritures encore en cours du précédent avant de relire la base.
/// </summary>
public sealed class ScoreboardWriteQueue
{
    private readonly object _gate = new();
    private Task _last = Task.CompletedTask;

    public Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        lock (_gate)
        {
            var run = RunAfterAsync(_last, work);
            _last = run;
            return run;
        }
    }

    public Task RunAsync(Func<Task> work) => RunAsync(async () =>
    {
        await work().ConfigureAwait(false);
        return true;
    });

    /// <summary>Se termine quand tout ce qui a été demandé jusqu'ici est fait.</summary>
    public Task FlushAsync() => RunAsync(() => Task.CompletedTask);

    private static async Task<T> RunAfterAsync<T>(Task previous, Func<Task<T>> work)
    {
        // Toujours sur un fil de travail : une écriture ne doit ni bloquer ni attendre l'affichage.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ForceYielding);
        return await work().ConfigureAwait(false);
    }
}
