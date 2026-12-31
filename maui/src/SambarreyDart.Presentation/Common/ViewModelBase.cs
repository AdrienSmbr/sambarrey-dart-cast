using CommunityToolkit.Mvvm.ComponentModel;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Base de tous les ViewModels. La page appelle <see cref="ApplyParameters"/> avant
/// <see cref="OnAppearingAsync"/>, puis <see cref="OnDisappearingAsync"/> quand elle quitte l'écran.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    /// <summary>Paramètres de navigation (clés de <c>Routes.Parameters</c>).</summary>
    public virtual void ApplyParameters(IReadOnlyDictionary<string, object> parameters)
    {
    }

    public virtual Task OnAppearingAsync() => Task.CompletedTask;

    public virtual Task OnDisappearingAsync() => Task.CompletedTask;
}
