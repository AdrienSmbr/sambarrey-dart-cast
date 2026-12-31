using CommunityToolkit.Mvvm.ComponentModel;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Base des ViewModels d'écran. La page appelle <see cref="OnAppearingAsync"/> en s'ouvrant, puis
/// <see cref="OnDisappearingAsync"/> quand elle quitte l'écran.
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    public virtual Task OnAppearingAsync() => Task.CompletedTask;

    public virtual Task OnDisappearingAsync() => Task.CompletedTask;
}
