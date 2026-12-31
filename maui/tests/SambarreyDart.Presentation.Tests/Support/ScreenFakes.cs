using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Tests.Support;

/// <summary>Répond toujours pareil aux confirmations, et retient ce qui a été demandé.</summary>
internal sealed class ScriptedDialogs(bool confirms = true) : IDialogService
{
    public bool Confirms { get; set; } = confirms;

    public List<string> Asked { get; } = [];

    public Task AlertAsync(string title, string message, string accept = "OK")
    {
        Asked.Add($"{title}\n{message}");
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(
        string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false)
    {
        Asked.Add($"{title}\n{message}");
        return Task.FromResult(Confirms);
    }

    public void Toast(string message)
    {
    }
}

internal sealed class RecordingNavigation : INavigationService
{
    public List<(string Route, IReadOnlyDictionary<string, object>? Parameters)> Opened { get; } = [];

    public int BackCount { get; private set; }

    public Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null)
    {
        Opened.Add((route, parameters));
        return Task.CompletedTask;
    }

    public Task GoBackAsync()
    {
        BackCount++;
        return Task.CompletedTask;
    }
}
