using SambarreyDart.Data;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Tient à jour les données d'un écran sans travailler pour rien.
///
/// Le chargement n'a lieu que si l'écran est affiché et si une des tables suivies a bougé depuis la
/// dernière fois. Les changements qui arrivent pendant un chargement n'en déclenchent qu'un de plus.
/// </summary>
public sealed class SnapshotRefresher : IDisposable
{
    private readonly IDataChangeNotifier _source;
    private readonly string[] _tables;
    private readonly Func<Task> _load;
    private readonly object _gate = new();

    private Task _running = Task.CompletedTask;
    private bool _isLoading;
    private bool _isStale = true;
    private bool _isVisible;

    /// <param name="load">Lit la base et publie le résultat. Peut être appelé depuis n'importe quel fil.</param>
    public SnapshotRefresher(IDataChangeNotifier source, IEnumerable<string> tables, Func<Task> load)
    {
        _source = source;
        _tables = [.. tables];
        _load = load;
        _source.Changed += OnChanged;
    }

    /// <summary>L'écran s'affiche : charge si nécessaire et rend la main une fois les données à jour.</summary>
    public Task ShowAsync()
    {
        lock (_gate)
        {
            _isVisible = true;
        }

        return RefreshAsync();
    }

    /// <summary>L'écran disparaît : les changements sont seulement retenus pour la prochaine fois.</summary>
    public void Hide()
    {
        lock (_gate)
        {
            _isVisible = false;
        }
    }

    public void Dispose() => _source.Changed -= OnChanged;

    private void OnChanged(object? sender, DataChangedEventArgs e)
    {
        if (!e.Touches(_tables)) return;
        lock (_gate)
        {
            _isStale = true;
        }

        _ = RefreshAsync();
    }

    private Task RefreshAsync()
    {
        lock (_gate)
        {
            if (_isLoading) return _running;
            if (!_isVisible || !_isStale) return Task.CompletedTask;
            _isLoading = true;
            return _running = Task.Run(LoadWhileStaleAsync);
        }
    }

    private async Task LoadWhileStaleAsync()
    {
        while (true)
        {
            lock (_gate)
            {
                if (!_isVisible || !_isStale)
                {
                    _isLoading = false;
                    return;
                }

                _isStale = false;
            }

            try
            {
                await _load().ConfigureAwait(false);
            }
            catch
            {
                lock (_gate)
                {
                    _isStale = true;
                    _isLoading = false;
                }

                throw;
            }
        }
    }
}
