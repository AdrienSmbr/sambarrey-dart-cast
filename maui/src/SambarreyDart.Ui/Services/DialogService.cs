using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Ui.Services;

/// <summary>
/// Dialogues simples, affichés un par un par <c>DialogHost</c>. Une demande faite pendant qu'un dialogue
/// est ouvert attend son tour.
/// </summary>
public sealed class DialogService : IDialogService
{
    public enum DialogKind { Alert, Confirm, Prompt, Choose }

    public sealed class Request(DialogKind kind, string title, string? message, string accept, string? cancel)
    {
        internal TaskCompletionSource<object?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public DialogKind Kind { get; } = kind;
        public string Title { get; } = title;
        public string? Message { get; } = message;
        public string Accept { get; } = accept;
        public string? Cancel { get; } = cancel;
        public bool IsDestructive { get; init; }
        public string Text { get; set; } = "";
        public string? Placeholder { get; init; }
        public IReadOnlyList<string> Options { get; init; } = [];
    }

    private readonly Queue<Request> _pending = new();

    public event Action? Changed;

    public event Action<string>? ToastRequested;

    public Request? Current { get; private set; }

    public Task AlertAsync(string title, string message, string accept = "OK") =>
        ShowAsync(new Request(DialogKind.Alert, title, message, accept, null));

    public async Task<bool> ConfirmAsync(
        string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false) =>
        await ShowAsync(new Request(DialogKind.Confirm, title, message, accept, cancel) { IsDestructive = isDestructive }) is true;

    public async Task<string?> PromptAsync(
        string title, string? message = null, string? initialValue = null, string? placeholder = null,
        string accept = "Valider", string cancel = "Annuler") =>
        await ShowAsync(new Request(DialogKind.Prompt, title, message, accept, cancel)
        {
            Text = initialValue ?? "",
            Placeholder = placeholder,
        }) as string;

    public async Task<int?> ChooseAsync(string title, IReadOnlyList<string> options, string cancel = "Annuler") =>
        await ShowAsync(new Request(DialogKind.Choose, title, null, "", cancel) { Options = options }) as int?;

    public void Toast(string message) => ToastRequested?.Invoke(message);

    /// <summary>Ferme le dialogue courant avec sa réponse ; <c>null</c> pour une annulation.</summary>
    public void Close(object? result)
    {
        var closed = Current;
        if (closed is null) return;
        Current = _pending.Count > 0 ? _pending.Dequeue() : null;
        closed.Result.TrySetResult(result);
        Changed?.Invoke();
    }

    private Task<object?> ShowAsync(Request request)
    {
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
