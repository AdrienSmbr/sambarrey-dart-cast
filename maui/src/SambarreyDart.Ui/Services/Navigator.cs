using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Ui.Services;

/// <summary>
/// Navigation de l'app : une pile d'écrans en mémoire, sans URL.
///
/// Ouvrir un onglet vide la pile ; les autres écrans s'empilent et <see cref="GoBackAsync"/> les dépile.
/// </summary>
public sealed class Navigator : INavigationService
{
    /// <summary>Un écran ouvert. La clé change à chaque ouverture : rouvrir le même écran le recrée.</summary>
    public sealed record Entry(int Key, string Route, IReadOnlyDictionary<string, object> Parameters);

    private static readonly IReadOnlyDictionary<string, object> NoParameters = new Dictionary<string, object>();

    private static readonly HashSet<string> Tabs =
        [Routes.Setup, Routes.Players, Routes.History, Routes.Leaderboard, Routes.Training, Routes.Settings];

    private readonly List<Entry> _stack = [new Entry(0, Routes.Setup, NoParameters)];
    private int _nextKey = 1;
    private readonly List<OpenedWindow> _windows = [];
    private Func<bool>? _backHandler;

    /// <summary>Levé après chaque changement d'écran.</summary>
    public event Action? Changed;

    public Entry Current => _stack[^1];

    /// <summary>Onglet auquel appartient l'écran courant, pour la barre du bas.</summary>
    public string CurrentTab => _stack[0].Route;

    /// <summary>La barre du bas disparaît dès qu'un écran est empilé (partie, séance).</summary>
    public bool IsTabVisible => _stack.Count == 1;

    public static bool IsTab(string route) => Tabs.Contains(route);

    public Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null)
    {
        // Un double appui sur un appareil lent demande deux fois le même écran : il ne s'empile qu'une fois.
        if (Current.Route == route) return Task.CompletedTask;

        if (IsTab(route)) _stack.Clear();
        _stack.Add(new Entry(_nextKey++, route, parameters ?? NoParameters));
        OnChanged();
        return Task.CompletedTask;
    }

    public Task GoBackAsync()
    {
        if (_stack.Count > 1)
        {
            _stack.RemoveAt(_stack.Count - 1);
            OnChanged();
        }

        return Task.CompletedTask;
    }

    /// <summary>Rouvre l'accueil à neuf, même s'il est déjà affiché : la sortie de secours après une panne.</summary>
    public void GoHome()
    {
        _windows.Clear();
        _stack.Clear();
        _stack.Add(new Entry(_nextKey++, Routes.Setup, NoParameters));
        OnChanged();
    }

    /// <summary>
    /// L'écran courant répond au bouton retour de l'appareil, jusqu'au prochain changement d'écran. Il rend faux
    /// s'il n'a rien à en faire.
    /// </summary>
    public void HandleBack(Func<bool> handler) => _backHandler = handler;

    /// <summary>Une fenêtre s'ouvre : le bouton retour la ferme avant tout le reste. À libérer quand elle disparaît.</summary>
    public IDisposable OpenWindow(Action close)
    {
        var window = new OpenedWindow(this, close);
        _windows.Add(window);
        return window;
    }

    /// <summary>Bouton retour de l'appareil : ferme la fenêtre du dessus, sinon fait comme la flèche de l'écran.</summary>
    /// <returns>Faux sur un onglet sans rien d'ouvert : c'est l'app que l'on quitte.</returns>
    public bool RequestBack()
    {
        if (_windows.Count > 0)
        {
            _windows[^1].Close();
            return true;
        }

        if (_backHandler?.Invoke() == true) return true;
        if (IsTabVisible) return false;
        _ = GoBackAsync();
        return true;
    }

    private void OnChanged()
    {
        _backHandler = null;
        Changed?.Invoke();
    }

    private sealed class OpenedWindow(Navigator navigator, Action close) : IDisposable
    {
        public void Close() => close();

        public void Dispose() => navigator._windows.Remove(this);
    }
}
