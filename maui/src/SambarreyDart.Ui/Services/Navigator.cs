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
    private Func<Task>? _backHandler;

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
        _stack.Clear();
        _stack.Add(new Entry(_nextKey++, Routes.Setup, NoParameters));
        OnChanged();
    }

    /// <summary>L'écran courant décide lui-même de ce que fait le bouton retour de l'appareil, jusqu'au prochain changement.</summary>
    public void HandleBack(Func<Task> handler) => _backHandler = handler;

    /// <summary>Bouton retour de l'appareil : comme la flèche de l'écran, confirmation comprise.</summary>
    public Task RequestBackAsync() => _backHandler?.Invoke() ?? GoBackAsync();

    private void OnChanged()
    {
        _backHandler = null;
        Changed?.Invoke();
    }
}
