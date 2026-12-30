using Platform.Domain;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Application.Book;

public interface IBookStore
{
    Task<bool> HasAsync(Subject subject, BookingKind kind, CancellationToken cancellationToken);

    Task<long> SumAsync(Pot pot, CancellationToken cancellationToken);

    Task LockAsync(Guid owner, CancellationToken cancellationToken);

    void Add(Booking booking);
}

public sealed class MoneyBook(IBookStore store, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task<Booking?> BookAsync(
        Subject subject, BookingKind kind, IReadOnlyList<Movement> movements, CancellationToken cancellationToken)
    {
        if (await store.HasAsync(subject, kind, cancellationToken))
        {
            return null;
        }

        var booking = new Booking(new BookingId(identifiers.Next()), subject, kind, clock.GetUtcNow(), movements);

        if (booking.Lines.Count == 0)
        {
            return null;
        }

        store.Add(booking);
        return booking;
    }

    public Task LockAsync(Guid owner, CancellationToken cancellationToken) => store.LockAsync(owner, cancellationToken);

    public async Task<long> OwedToAsync(Guid person, CancellationToken cancellationToken) =>
        -await store.SumAsync(new Pot(Purpose.OwedToPerson, person), cancellationToken);

    public Task<long> OwedByAsync(Guid person, CancellationToken cancellationToken) =>
        store.SumAsync(new Pot(Purpose.OwedByPerson, person), cancellationToken);
}
