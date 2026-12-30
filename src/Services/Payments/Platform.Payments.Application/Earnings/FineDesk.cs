using Platform.Application;
using Platform.Payments.Application.Book;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Earnings;

namespace Platform.Payments.Application.Earnings;

public sealed class FineDesk(IEarningStore store, MoneyBook book, IEventPublisher publisher, TimeProvider clock)
{
    public const string Subject = "fine";

    public async Task GiveAsync(Guid id, Guid earnerId, long paisa, DateTimeOffset givenAt, CancellationToken cancellationToken)
    {
        await book.LockAsync(earnerId, cancellationToken);

        if (await store.FindFineAsync(id, cancellationToken) is null)
        {
            store.Add(new EarnerFine(new EarnerFineId(id), earnerId, paisa, givenAt));
        }
    }

    public async Task RemoveAsync(Guid id, Guid earnerId, CancellationToken cancellationToken)
    {
        await book.LockAsync(earnerId, cancellationToken);

        if (await store.FindFineAsync(id, cancellationToken) is not { } fine || fine.EarnerId != earnerId)
        {
            throw new InvalidOperationException($"The fine {id} was removed before it was given.");
        }

        if (fine.Remove(clock.GetUtcNow()) is { } back)
        {
            await book.BookAsync(new Subject(Subject, id), BookingKind.Undone, [back], cancellationToken);
        }
    }

    public async Task TakeAsync(Guid earnerId, CancellationToken cancellationToken)
    {
        var rest = await book.OwedToAsync(earnerId, cancellationToken) - await book.OwedByAsync(earnerId, cancellationToken);

        foreach (var fine in await store.ListOpenFinesAsync(earnerId, cancellationToken))
        {
            if (fine.Paisa > rest)
            {
                return;
            }

            rest -= fine.Paisa;
            await book.BookAsync(
                new Subject(Subject, fine.Id.Value), BookingKind.FineTaken, [fine.Take(clock.GetUtcNow())], cancellationToken);
            await publisher.PublishAsync(
                new EarnerFineTaken(fine.Id.Value, earnerId, fine.Paisa, clock.GetUtcNow()), earnerId.ToString());
        }
    }
}

public sealed class RewardDesk(MoneyBook book)
{
    public const string Subject = "reward";

    public async Task GiveAsync(Guid id, Guid earnerId, long paisa, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        await book.LockAsync(earnerId, cancellationToken);
        await book.BookAsync(
            new Subject(Subject, id),
            BookingKind.Rewarded,
            [new Movement(new Pot(Purpose.OwedToPerson, earnerId), new Pot(Purpose.CampaignCost), paisa)],
            cancellationToken);
    }
}
