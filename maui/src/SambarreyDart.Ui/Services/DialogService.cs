using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Ui.Services;

/// <summary>
/// Dialogues simples, affichés un par un par <c>DialogHost</c>. Une demande faite pendant qu'un dialogue
/// est ouvert attend son tour.
/// </summary>
public sealed class DialogService : IDialogService
{
    public sealed class Request(string title, string message, string accept, string? cancel)
    {
        internal TaskCompletionSource<bool> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Title { get; } = title;
        public string Message { get; } = message;
        public string Accept { get; } = accept;

        /// <summary>Absent d'une simple information, qui n'a rien à annuler.</summary>
        public string? Cancel { get; } = cancel;
        public bool IsDestructive { get; init; }
    }

    private readonly Queue<Request> _pending = new();

    public event Action? Changed;

    public event Action<string>? ToastRequested;

    public Request? Current { get; private set; }

    public Task AlertAsync(string title, string message, string accept = "OK") =>
        ShowAsync(new Request(title, message, accept, null));

    public Task<bool> ConfirmAsync(
        string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false) =>
        ShowAsync(new Request(title, message, accept, cancel) { IsDestructive = isDestructive });

    public void Toast(string message) => ToastRequested?.Invoke(message);

    /// <summary>Ferme le dialogue courant avec sa réponse ; faux pour une annulation.</summary>
    public void Close(bool result)
    {
        var closed = Current;
        if (closed is null) return;
        Current = _pending.Count > 0 ? _pending.Dequeue() : null;
        closed.Result.TrySetResult(result);
        Changed?.Invoke();
    }

    private Task<bool> ShowAsync(Request request)
    {
        // Un double appui sur un appareil lent pose deux fois la même question : une seule est affichée, l'autre est annulée.
        if (Current is { } open && open.Title == request.Title && open.Message == request.Message) return Task.FromResult(false);

        if (Current is null)
        {
            Current = request;
            Changed?.Invoke();
        }
        else
        {
            _pending.Enqueue(request);
        }

        return request.Result.Task;
    }
}
