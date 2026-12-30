namespace Platform.Payments.Application.Transfers;

public enum CompanyAnswer
{
    Unknown,
    Silent,
    Started,
    Waiting,
    Paid,
    Refused,
}

public sealed record CompanyCard(string Code, string LastDigits);

public sealed record CompanyWord(CompanyAnswer Answer, long Paisa = 0, string? CompanyNumber = null, CompanyCard? Card = null);

public sealed record MoneyIn(Guid Number, long Paisa, string Way, bool KeepsCard, string? SavedCard);

public sealed record Receiver(string Way, string Number, string Holder, IReadOnlyDictionary<string, string> Fields);

public sealed record MoneyOut(Guid Number, long Paisa, Receiver? Receiver, string? PaysBack);

public sealed record CompanyEntry(Guid Number, long Paisa);

public sealed record CompanySettlement(string Number, long Gross, long Charge)
{
    public long Net => Gross - Charge;
}

public interface IPaymentCompany
{
    bool IsOpen { get; }

    Task<Uri?> StartAsync(MoneyIn money, CancellationToken cancellationToken);

    Task SendAsync(MoneyOut money, CancellationToken cancellationToken);

    Task ForgetCardAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyEntry>> ListAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanySettlement>> ListSettlementsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<CompanySettlement?> FindSettlementAsync(string text, CancellationToken cancellationToken);

    Task<CompanyWord> AskAsync(Guid number, CancellationToken cancellationToken);
}
