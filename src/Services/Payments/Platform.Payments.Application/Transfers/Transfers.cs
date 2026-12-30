using System.Text.Json;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Transfers;

public interface ITransferStore
{
    Task<IReadOnlyList<TransferId>> ListDueAsync(DateTimeOffset now, int most, CancellationToken cancellationToken);

    Task<Transfer?> FindAsync(TransferId id, CancellationToken cancellationToken);

    void Add(Transfer transfer);
}

public interface IPauses
{
    TimeSpan After(int tries);
}

public sealed class TransferDesk(
    ITransferStore transfers, IIdentifierSource identifiers, IPersonalData personalData, TimeProvider clock)
{
    public Transfer Pay(TransferKind kind, Guid subjectId, long paisa, Receiver receiver) =>
        Add(kind, subjectId, paisa, personalData.Protect(JsonSerializer.Serialize(receiver)), null);

    public Transfer PayBack(Guid subjectId, long paisa, string companyNumber) =>
        Add(TransferKind.Refund, subjectId, paisa, null, companyNumber);

    public Receiver? ReadReceiver(Transfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        return transfer.Receiver is { } content ? JsonSerializer.Deserialize<Receiver>(personalData.Reveal(content)) : null;
    }

    private Transfer Add(TransferKind kind, Guid subjectId, long paisa, byte[]? receiver, string? paysBack)
    {
        var transfer = new Transfer(
            new TransferId(identifiers.Next()), kind, subjectId, paisa, receiver, paysBack, clock.GetUtcNow());
        transfers.Add(transfer);
        return transfer;
    }
}

public sealed class TransferRound(
    ITransferStore transfers,
    TransferDesk desk,
    IPaymentCompany company,
    IPauses pauses,
    IUnitOfWork work,
    TimeProvider clock)
{
    private const int AtOnce = 50;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!company.IsOpen)
        {
            return;
        }

        foreach (var id in await transfers.ListDueAsync(clock.GetUtcNow(), AtOnce, cancellationToken))
        {
            await SendAsync(id, cancellationToken);
        }
    }

    private async Task SendAsync(TransferId id, CancellationToken cancellationToken)
    {
        MoneyOut? money = null;
        var taken = await work.ExecuteAsync(
            async token =>
            {
                if (await transfers.FindAsync(id, token) is { IsOver: false, NextAt: { } due } transfer && due <= clock.GetUtcNow())
                {
                    money = new MoneyOut(id.Value, transfer.Paisa, desk.ReadReceiver(transfer), transfer.PaysBack);
                    transfer.Try(clock.GetUtcNow() + pauses.After(transfer.Tries));
                }

                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (!taken.Succeeded || money is null || await AskAsync(money, cancellationToken) is not { } word)
        {
            return;
        }

        await work.ExecuteAsync(
            async token =>
            {
                (await transfers.FindAsync(id, token))?.End(
                    word.Answer == CompanyAnswer.Paid, word.CompanyNumber, clock.GetUtcNow());
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    private async Task<CompanyWord?> AskAsync(MoneyOut money, CancellationToken cancellationToken)
    {
        try
        {
            var word = await company.AskAsync(money.Number, cancellationToken);

            if (word.Answer == CompanyAnswer.Unknown)
            {
                await company.SendAsync(money, cancellationToken);
                word = await company.AskAsync(money.Number, cancellationToken);
            }

            return word.Answer is CompanyAnswer.Paid or CompanyAnswer.Refused ? word : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return null;
        }
    }
}
