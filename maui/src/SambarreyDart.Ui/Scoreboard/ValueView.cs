using Microsoft.AspNetCore.Components;

namespace SambarreyDart.Ui.Scoreboard;

/// <summary>
/// Morceau d'écran qui n'affiche qu'une valeur figée : il ne se redessine que si elle a changé. Blazor, lui,
/// redessinerait à chaque lancer tout composant dont un paramètre n'est pas un type simple.
/// </summary>
public abstract class ValueView<TValue> : ComponentBase
    where TValue : class
{
    private TValue? _rendered;
    private bool _renderedAnimated;

    [Parameter, EditorRequired] public TValue Value { get; set; } = null!;

    /// <summary>Animations brèves de cette carte (réglage de l'utilisateur).</summary>
    [Parameter] public bool Animated { get; set; }

    protected override bool ShouldRender() => Animated != _renderedAnimated || !Value.Equals(_rendered);

    /// <summary>
    /// Première ligne du dessin de chaque vue. À noter à ce moment-là et pas dans <see cref="ShouldRender"/> :
    /// la valeur peut encore changer entre la décision de redessiner et le dessin.
    /// </summary>
    protected void Remember()
    {
        _rendered = Value;
        _renderedAnimated = Animated;
    }
}
