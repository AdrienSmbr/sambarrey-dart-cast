namespace SambarreyDart.Cast;

/// <summary>Un message applicatif en attente de départ.</summary>
internal sealed class PendingSend
{
    private readonly TaskCompletionSource<CastSendResult> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public PendingSend(string @namespace, string json)
    {
        Namespace = @namespace;
        Json = json;
    }

    public string Namespace { get; }

    public string Json { get; }

    public Task<CastSendResult> Task => _completion.Task;

    public void Complete(CastSendResult result) => _completion.TrySetResult(result);
}

/// <summary>
/// File des envois, où le dernier message d'un canal remplace celui qui attendait.
///
/// La télé reçoit des instantanés complets : quand plusieurs attendent, seul le
/// plus récent a un intérêt, et envoyer les autres ne ferait que retarder le bon.
/// Les messages restants partent dans l'ordre où ils ont été déposés.
/// </summary>
internal sealed class PendingSendQueue
{
    private readonly LinkedList<PendingSend> _items = new();
    private readonly SemaphoreSlim _signal = new(0);

    /// <summary>Dépose un message et renvoie celui qu'il a remplacé, s'il y en avait un.</summary>
    public (PendingSend Item, PendingSend? Superseded) Enqueue(string @namespace, string json)
    {
        var item = new PendingSend(@namespace, json);
        PendingSend? superseded = null;
        lock (_items)
        {
            for (var node = _items.First; node is not null; node = node.Next)
            {
                if (node.Value.Namespace != @namespace) continue;
                superseded = node.Value;
                _items.Remove(node);
                break;
            }

            _items.AddLast(item);
        }

        _signal.Release();
        return (item, superseded);
    }

    /// <summary>Attend qu'un message soit (peut-être) disponible.</summary>
    public Task WaitAsync(CancellationToken cancellationToken) => _signal.WaitAsync(cancellationToken);

    /// <summary>Retire le plus ancien message en attente.</summary>
    public bool TryTake(out PendingSend item)
    {
        lock (_items)
        {
            if (_items.First is { } node)
            {
                item = node.Value;
                _items.RemoveFirst();
                return true;
            }
        }

        item = null!;
        return false;
    }
}
