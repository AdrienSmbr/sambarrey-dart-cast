namespace SambarreyDart.Data.Transfer;

/// <summary>Résultat d'un export ou d'un import, affiché tel quel à l'utilisateur.</summary>
public abstract record TransferResult(string Message)
{
    public sealed record Success(string Message) : TransferResult(Message);

    public sealed record Failure(string Message) : TransferResult(Message);
}
