using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Input;

namespace SambarreyDart.Presentation.DevLab;

/// <summary>Un 501 fictif, sortie en double, pour essayer le pavé sans partie : rien n'est enregistré.</summary>
public sealed class KeypadPreview
{
    private const int StartingScore = 501;

    private readonly Stack<(int Remaining, List<DartThrowDisplay> Darts, string? BustMessage)> _history = new();

    public int Remaining { get; private set; } = StartingScore;

    public List<DartThrowDisplay> Darts { get; private set; } = [];

    public string? BustMessage { get; private set; }

    /// <summary>Une volée finie, un dépassement ou un 501 bouclé : le lancer suivant ouvre une nouvelle volée.</summary>
    private bool IsTurnOver => Darts.Count >= NumpadLabel.DartsPerTurn || BustMessage is not null || Remaining == 0;

    public int DartsRemaining => IsTurnOver ? NumpadLabel.DartsPerTurn : NumpadLabel.DartsPerTurn - Darts.Count;

    public void Throw(int baseValue, int multiplier)
    {
        _history.Push((Remaining, Darts, BustMessage));
        var startsTurn = IsTurnOver;
        if (Remaining == 0) Remaining = StartingScore;
        var dart = new DartThrowDisplay(baseValue, multiplier);
        Darts = startsTurn ? [dart] : [.. Darts, dart];

        var next = Remaining - dart.Points;
        BustMessage = next < 0 ? "Bust : score dépassé !"
            : next == 1 ? "Bust : impossible de laisser 1 en double"
            : next == 0 && multiplier != 2 ? "Bust : il faut finir sur un double"
            : null;
        if (BustMessage is null) Remaining = next;
    }

    public void MissTurn()
    {
        for (var missing = DartsRemaining; missing > 0; missing--) Throw(0, 1);
    }

    public void Undo()
    {
        if (_history.Count == 0) return;
        (Remaining, Darts, BustMessage) = _history.Pop();
    }
}
