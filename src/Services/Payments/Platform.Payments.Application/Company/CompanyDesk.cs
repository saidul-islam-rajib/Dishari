using System.Text.Json;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Company;

namespace Platform.Payments.Application.Company;

public interface ICompanyAccountStore
{
    Task<IReadOnlyList<CompanyAccount>> ListAsync(CancellationToken cancellationToken);

    Task<CompanyAccount?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<CompanyAccount?> FindInUseAsync(CancellationToken cancellationToken);

    Task<bool> IsOneWaitingAsync(CancellationToken cancellationToken);

    Task LockAsync(CancellationToken cancellationToken);

    Task ReplaceAsync(DateTimeOffset now, CancellationToken cancellationToken);

    void Add(CompanyAccount account);
}

public sealed record CompanyAccountRow(
    Guid Id,
    CompanyAccountState State,
    string Holder,
    string Bank,
    string Branch,
    string LastDigits,
    Guid AskedBy,
    DateTimeOffset AskedAt,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateTimeOffset? InUseAt,
    DateTimeOffset? EndedAt);

public sealed record CompanyRoom(bool IsReady, bool HasPaymentCompany, IReadOnlyList<CompanyAccountRow> Accounts);

public sealed class CompanyDesk(
    ICompanyAccountStore accounts, IPaymentCompany company, IPersonalData personalData, ICurrentUser user)
{
    public const string Way = "bank";
    public const string BankField = "bank";
    public const string BranchField = "branch";

    public Guid MemberId => user.AccountId!.Value;

    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        company.IsOpen && await accounts.FindInUseAsync(cancellationToken) is not null;

    public Receiver ReadReceiver(CompanyAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return JsonSerializer.Deserialize<Receiver>(personalData.Reveal(account.Content))!;
    }

    public async Task<Receiver?> ReadOwnAsync(CancellationToken cancellationToken) =>
        await accounts.FindInUseAsync(cancellationToken) is { } account ? ReadReceiver(account) : null;

    public byte[] Lock(Receiver receiver) => personalData.Protect(JsonSerializer.Serialize(receiver));

    public async Task<Result<CompanyAccount>> TakeAsync(Guid id, CancellationToken cancellationToken)
    {
        await accounts.LockAsync(cancellationToken);
        return await accounts.FindAsync(id, cancellationToken) is { } account
            ? account
            : new Error(CompanyErrorCodes.UnknownAccount, ErrorKind.NotFound);
    }

    public async Task<CompanyRoom> ShowAsync(CancellationToken cancellationToken)
    {
        var all = await accounts.ListAsync(cancellationToken);
        return new CompanyRoom(
            company.IsOpen && all.Any(account => account.State == CompanyAccountState.InUse),
            company.IsOpen,
            [.. all.OrderByDescending(account => account.AskedAt).Select(ToRow)]);
    }

    private CompanyAccountRow ToRow(CompanyAccount account)
    {
        var receiver = ReadReceiver(account);
        return new CompanyAccountRow(
            account.Id.Value,
            account.State,
            receiver.Holder,
            account.Bank,
            receiver.Fields[BranchField],
            account.LastDigits,
            account.AskedBy,
            account.AskedAt,
            account.DecidedBy,
            account.DecidedAt,
            account.InUseAt,
            account.EndedAt);
    }
}

public sealed record ReadCompany : IQuery<CompanyRoom>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ReadCompanyHandler(CompanyDesk desk) : IRequestHandler<ReadCompany, CompanyRoom>
{
    public async Task<Result<CompanyRoom>> HandleAsync(ReadCompany request, CancellationToken cancellationToken) =>
        await desk.ShowAsync(cancellationToken);
}
