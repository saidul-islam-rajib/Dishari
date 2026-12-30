using Microsoft.EntityFrameworkCore;
using Platform.Payments.Application.Statements;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Statements;

internal sealed class StatementStore(PaymentsContext context) : IStatementStore
{
    private static readonly Purpose[] _ofPeople = [Purpose.OwedToPerson, Purpose.OwedByPerson];

    public async Task<IReadOnlyList<FinishedOrder>> ListEarnedAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.FinishedOrders.AsNoTracking()
            .Where(order => order.EarnerId == earnerId && order.FinishedAt >= from && order.FinishedAt < to)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FinishedOrder>> ListBookedAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.FinishedOrders.AsNoTracking()
            .Where(order => order.EarnerId == earnerId && context.Bookings.Any(booking =>
                booking.SubjectKind == order.Kind
                && booking.SubjectId == order.OrderId
                && booking.Kind == BookingKind.Earned
                && booking.BookedAt >= from
                && booking.BookedAt < to))
            .ToListAsync(cancellationToken);

    public async Task<long> SumBeforeAsync(Guid person, DateTimeOffset before, CancellationToken cancellationToken) =>
        -await context.Bookings.Where(booking => booking.BookedAt < before)
            .SelectMany(booking => booking.Lines)
            .Where(line => line.Owner == person && _ofPeople.Contains(line.Purpose))
            .SumAsync(line => line.Paisa, cancellationToken);

    public async Task<IReadOnlyList<BookedSum>> SumAsync(
        Guid person, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.Bookings.Where(booking => booking.BookedAt >= from && booking.BookedAt < to)
            .SelectMany(booking => booking.Lines, (booking, line) => new { booking.Kind, booking.SubjectKind, line })
            .Where(row => row.line.Owner == person && _ofPeople.Contains(row.line.Purpose))
            .GroupBy(row => new { row.Kind, row.SubjectKind, row.line.Purpose, IsPlus = row.line.Paisa < 0 })
            .Select(rows => new BookedSum(
                rows.Key.Kind, rows.Key.SubjectKind, rows.Key.Purpose, rows.Key.IsPlus, -rows.Sum(row => row.line.Paisa)))
            .ToListAsync(cancellationToken);
}

internal sealed class ReceiptStore(PaymentsContext context) : IReceiptStore
{
    public async Task<IReadOnlyList<FinishedOrder>> ListOrdersAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, Guid? after, int size, CancellationToken cancellationToken)
    {
        var end = after is { } id
            ? await context.FinishedOrders.Where(order => order.OrderId == id && order.EarnerId == earnerId)
                .Select(order => (DateTimeOffset?)order.FinishedAt).FirstOrDefaultAsync(cancellationToken) ?? to
            : to;
        return await context.FinishedOrders.AsNoTracking()
            .Where(order => order.EarnerId == earnerId && order.FinishedAt >= from && order.FinishedAt < end)
            .OrderByDescending(order => order.FinishedAt).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FinishedOrder>> ListPaidOrdersAsync(
        Guid payerId, DateTimeOffset before, int size, CancellationToken cancellationToken) =>
        await context.FinishedOrders.AsNoTracking()
            .Where(order => order.PayerId == payerId && order.FinishedAt < before)
            .OrderByDescending(order => order.FinishedAt).Take(size).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaidOrder>> ListPaidChargesAsync(
        Guid payerId, DateTimeOffset before, int size, CancellationToken cancellationToken) =>
        await ReadAsync(
            context.Charges
                .Where(charge => charge.PayerId == payerId
                    && charge.State == ChargeState.Paid
                    && charge.EndedAt < before
                    && !context.FinishedOrders.Any(order =>
                        order.Kind == charge.Kind && order.OrderId == charge.OrderId && order.PayerId == payerId))
                .OrderByDescending(charge => charge.EndedAt).Take(size),
            cancellationToken);

    public Task<FinishedOrder?> FindOrderAsync(string kind, Guid orderId, CancellationToken cancellationToken) =>
        context.FinishedOrders.AsNoTracking().SingleOrDefaultAsync(
            order => order.Kind == kind && order.OrderId == orderId, cancellationToken);

    public async Task<PaidOrder?> FindPaidAsync(
        string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken) =>
        (await ReadAsync(
            context.Charges.Where(charge => charge.Kind == kind
                && charge.OrderId == orderId
                && charge.PayerId == payerId
                && charge.State == ChargeState.Paid),
            cancellationToken)).SingleOrDefault();

    public Task<long> SumToPlaceAsync(string kind, Guid orderId, Guid personId, CancellationToken cancellationToken) =>
        context.Refunds
            .Where(refund => refund.Kind == kind
                && refund.OrderId == orderId
                && refund.PersonId == personId
                && refund.Route == RefundRoute.Place
                && refund.State == RefundState.Moved)
            .SumAsync(refund => refund.Paisa, cancellationToken);

    private async Task<IReadOnlyList<PaidOrder>> ReadAsync(IQueryable<Charge> query, CancellationToken cancellationToken)
    {
        var charges = await query.AsNoTracking().ToListAsync(cancellationToken);
        Guid?[] tries = [.. charges.Select(charge => charge.PaidBy)];
        var back = await context.Refunds
            .Where(refund => tries.Contains(refund.TryId)
                && refund.State != RefundState.Stopped
                && refund.State != RefundState.Approval)
            .GroupBy(refund => refund.TryId!.Value)
            .Select(refunds => new { Try = refunds.Key, Paisa = refunds.Sum(refund => refund.Paisa) })
            .ToDictionaryAsync(sum => sum.Try, sum => sum.Paisa, cancellationToken);
        return [.. charges.Select(charge => new PaidOrder(charge, back.GetValueOrDefault(charge.PaidBy!.Value)))];
    }
}
