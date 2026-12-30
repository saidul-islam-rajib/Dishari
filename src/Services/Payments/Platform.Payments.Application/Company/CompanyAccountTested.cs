using Platform.Application;
using Platform.Payments.Application.Book;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Company;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Company;

public sealed class CompanyAccountTested(ICompanyAccountStore accounts, MoneyBook book, IEventPublisher publisher)
    : IDomainEventHandler<TransferEnded>
{
    public const string Subject = "company_account";

    public async Task HandleAsync(TransferEnded domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Kind != TransferKind.Test)
        {
            return;
        }

        await accounts.LockAsync(cancellationToken);

        if (await accounts.FindAsync(domainEvent.SubjectId, cancellationToken) is not { State: CompanyAccountState.Testing } account)
        {
            return;
        }

        if (domainEvent.IsSent)
        {
            await accounts.ReplaceAsync(domainEvent.OccurredAt, cancellationToken);
            await book.BookAsync(
                new Subject(Subject, account.Id.Value),
                BookingKind.PaidOut,
                [new Movement(new Pot(Purpose.OnTheWay), new Pot(Purpose.Company), domainEvent.Paisa)],
                cancellationToken);
            await publisher.PublishAsync(new CompanyAccountChanged(true, domainEvent.OccurredAt), Subject);
        }

        account.FinishTest(domainEvent.IsSent, domainEvent.OccurredAt);
    }
}
